// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences;

public partial class OccurrencesStorage
{
    const int ClaimOrderBackfillBatchSize = 500;
    const int ClaimCursorBatchSize = 128;

    static async Task<HashSet<string>> ReadLeases(IFindFluent<BsonDocument, BsonDocument> query, long now, ClaimCandidates reclaimable)
    {
        var leasedIds = new HashSet<string>(StringComparer.Ordinal);
        using var cursor = await query.ToCursorAsync();
        while (await cursor.MoveNextAsync())
        {
            foreach (var document in cursor.Current)
            {
                if (!leasedIds.Add(document["_id"].AsString))
                {
                    continue;
                }

                var expiry = document["expiry"];
                if (!expiry.IsBsonNull && expiry.ToInt64() <= now)
                {
                    reclaimable.Add(document);
                }
            }
        }

        return leasedIds;
    }

    static async Task ReadPending(IFindFluent<BsonDocument, BsonDocument> query, HashSet<string> leasedIds, ClaimCandidates pending)
    {
        using var cursor = await query.Sort(Builders<BsonDocument>.Sort.Ascending("claimOrder")).ToCursorAsync();
        while (await cursor.MoveNextAsync())
        {
            foreach (var document in cursor.Current)
            {
                var storedOrder = document.GetValue("claimOrder", BsonNull.Value);

                // Missing and null keys sort first and need their actual due/recorded order computed.
                // After them, stop only beyond the cutoff: Mongo's string order isn't .NET ordinal.
                if (!storedOrder.IsBsonNull && pending.IsPastCutoff(storedOrder.ToInt64()))
                {
                    return;
                }

                if (!leasedIds.Contains(document["_id"].AsString))
                {
                    pending.Add(document);
                }
            }
        }
    }

    async Task<IReadOnlyList<Occurrence>> ReadClaimCandidates(IClientSessionHandle session, TriggerId trigger, DateTimeOffset now, (int Max, int MaxInFlight) limits)
    {
        var filters = Builders<BsonDocument>.Filter;
        var forTrigger = filters.Eq("trigger", trigger.Value);
        var options = new FindOptions { BatchSize = ClaimCursorBatchSize };
        var expired = new ClaimCandidates(limits.Max);
        var leasedIds = await ReadLeases(_occurrences.Find(session, forTrigger & filters.Eq("state", (int)OccurrenceState.Leased), options), now.UtcTicks, expired);
        var window = OccurrenceClaimSelection.PendingWindow(leasedIds.Count, limits.Max, limits.MaxInFlight);
        var pending = new ClaimCandidates(window);
        if (window > 0)
        {
            // Both cursors use the same snapshot. Never send lease or tie IDs back in a find command.
            var claimable = forTrigger & filters.Eq("state", (int)OccurrenceState.Pending) &
                (filters.Eq("nextAttempt", BsonNull.Value) | filters.Lte("nextAttempt", now.UtcTicks));
            await ReadPending(_occurrences.Find(session, claimable, options), leasedIds, pending);
        }

        // The window already accounts for all leases, including payloads not retained here.
        return OccurrenceClaimSelection.Select([.. expired.Items, .. pending.Items], now, limits.Max, expired.Count + window);
    }

    async Task BackfillClaimOrder(TriggerId trigger)
    {
        var filters = Builders<BsonDocument>.Filter;
        var missing = filters.Eq("claimOrder", BsonNull.Value);
        var filter = filters.Eq("trigger", trigger.Value) & filters.In("state", [(int)OccurrenceState.Pending, (int)OccurrenceState.Leased]) & missing;
        var fields = Builders<BsonDocument>.Projection.Include("_id").Include("data");
        int count;
        do
        {
            var batch = await _occurrences.Find(filter).Project(fields).Limit(ClaimOrderBackfillBatchSize).ToListAsync();
            count = batch.Count;
            foreach (var document in batch)
            {
                var ticks = OccurrenceClaimSelection.OrderOf(JsonSerializer.Deserialize<Occurrence>(document["data"].AsString)!).UtcTicks;
                await _occurrences.UpdateOneAsync(Id(document["_id"].AsString) & missing, Builders<BsonDocument>.Update.Set("claimOrder", ticks));
            }
        }
        while (count == ClaimOrderBackfillBatchSize);
    }

    sealed class ClaimCandidates(int limit)
    {
        static readonly Comparer<(long Ticks, string Id)> _worstFirst = Comparer<(long Ticks, string Id)>.Create((left, right) =>
            left.Ticks == right.Ticks ? StringComparer.Ordinal.Compare(right.Id, left.Id) : right.Ticks.CompareTo(left.Ticks));
        readonly PriorityQueue<Occurrence, (long Ticks, string Id)> _best = new(_worstFirst);

        public int Count => _best.Count;
        public IEnumerable<Occurrence> Items => _best.UnorderedItems.Select(item => item.Element);

        public bool IsPastCutoff(long ticks) => Count == limit && _best.TryPeek(out _, out var cutoff) && ticks > cutoff.Ticks;

        public void Add(BsonDocument document)
        {
            if (limit <= 0)
            {
                return;
            }

            var storedOrder = document.GetValue("claimOrder", BsonNull.Value);
            if (!storedOrder.IsBsonNull && IsPastCutoff(storedOrder.ToInt64()))
            {
                return;
            }

            var occurrence = OccurrenceDocuments.ToOccurrence(document);
            var priority = (OccurrenceClaimSelection.OrderOf(occurrence).UtcTicks, occurrence.Id.Value);
            if (Count == limit)
            {
                _best.EnqueueDequeue(occurrence, priority);
            }
            else
            {
                _best.Enqueue(occurrence, priority);
            }
        }
    }
}
