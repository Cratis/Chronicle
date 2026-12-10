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

    async Task<IEnumerable<BsonDocument>> ReadClaimWindow(IClientSessionHandle session, TriggerId trigger, DateTimeOffset now, (int Max, int MaxInFlight) limits)
    {
        var filters = Builders<BsonDocument>.Filter;
        var forTrigger = filters.Eq("trigger", trigger.Value);
        var leased = await _occurrences.Find(session, forTrigger & filters.Eq("state", (int)OccurrenceState.Leased)).ToListAsync();
        var window = OccurrenceClaimSelection.PendingWindow(leased.Count, limits.Max, limits.MaxInFlight);
        if (window == 0)
        {
            return leased;
        }

        // A find cannot limit only one branch or derive its limit from the leases. Keep the reads in
        // the transaction; exclude observed lease IDs before applying the Pending limit.
        var claimable = forTrigger & filters.Eq("state", (int)OccurrenceState.Pending) & filters.Exists("claimOrder") &
            (filters.Eq("nextAttempt", BsonNull.Value) | filters.Lte("nextAttempt", now.UtcTicks));
        if (leased.Count > 0)
        {
            claimable &= filters.Nin("_id", leased.Select(document => document["_id"].AsString));
        }

        var pending = await _occurrences.Find(session, claimable).Sort(Builders<BsonDocument>.Sort.Ascending("claimOrder")).Limit(window).ToListAsync();
        if (pending.Count == window)
        {
            // MongoDB string order is not .NET ordinal order. Complete the tie at the cutoff
            // without a secondary sort that the claim-order index cannot serve.
            var cutoff = pending[^1]["claimOrder"];
            var seenAtCutoff = pending.Where(document => document["claimOrder"] == cutoff).Select(document => document["_id"].AsString);
            var tied = await _occurrences.Find(session, claimable & filters.Eq("claimOrder", cutoff) & filters.Nin("_id", seenAtCutoff)).ToListAsync();
            pending.AddRange(tied);
        }

        return leased.UnionBy(pending, document => document["_id"].AsString, StringComparer.Ordinal);
    }

    async Task BackfillClaimOrder(TriggerId trigger)
    {
        var filters = Builders<BsonDocument>.Filter;
        var missing = filters.Exists("claimOrder", false);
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
}
