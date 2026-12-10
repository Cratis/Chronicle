// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences;

/// <summary>
/// Stores infrastructure occurrences directly in a namespace or application database.
/// </summary>
/// <param name="database">The scoped database.</param>
public partial class OccurrencesStorage(IMongoDatabase database) : IOccurrencesStorage, IScheduleStorage
{
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();
    readonly IMongoCollection<BsonDocument> _occurrences = database.GetCollection<BsonDocument>(WellKnownCollectionNames.Occurrences);
    readonly IMongoCollection<BsonDocument> _fences = database.GetCollection<BsonDocument>(WellKnownCollectionNames.OccurrenceClaimFences);

    /// <summary>
    /// Gets the occurrence indexes.
    /// </summary>
    internal static IReadOnlyList<CreateIndexModel<BsonDocument>> Indexes { get; } =
    [
        new(Builders<BsonDocument>.IndexKeys.Ascending("trigger").Ascending("state"), new CreateIndexOptions { Name = "trigger-state" }),
        new(Builders<BsonDocument>.IndexKeys.Ascending("trigger").Ascending("state").Ascending("claimOrder"), new CreateIndexOptions { Name = "trigger-state-claimOrder" }),
        new(Builders<BsonDocument>.IndexKeys.Ascending("schedule").Ascending("state"), new CreateIndexOptions { Name = "schedule-state" }),
        new(Builders<BsonDocument>.IndexKeys.Ascending("owner").Ascending("state"), new CreateIndexOptions { Name = "owner-state" })
    ];

    /// <inheritdoc/>
    public async Task<OccurrenceRecordResult> Record(Occurrence occurrence)
    {
        await EnsureIndexes();
        try
        {
            await _occurrences.InsertOneAsync(OccurrenceDocuments.From(occurrence));
            return OccurrenceRecordResult.Recorded;
        }
        catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            var existing = await Get(occurrence.Id);
            if (existing is null)
            {
                throw;
            }

            return existing.Fingerprint == occurrence.Fingerprint ? OccurrenceRecordResult.AlreadyRecorded : OccurrenceRecordResult.OccurrenceIdConflict;
        }
    }

    /// <inheritdoc/>
    public async Task<Occurrence?> Get(OccurrenceId id)
    {
        var document = await _occurrences.Find(Id(id.Value)).SingleOrDefaultAsync();
        return document is null ? null : OccurrenceDocuments.ToOccurrence(document);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Occurrence>> GetForTrigger(TriggerId trigger)
    {
        var documents = await _occurrences.Find(new BsonDocument("trigger", trigger.Value)).ToListAsync();
        return documents.Select(OccurrenceDocuments.ToOccurrence).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Occurrence>> GetWindowForTrigger(TriggerId trigger, int limit)
    {
        var filters = Builders<BsonDocument>.Filter;
        var scoped = filters.Eq("trigger", trigger.Value);
        int[] terminalStates = [(int)OccurrenceState.Completed, (int)OccurrenceState.Quarantined, (int)OccurrenceState.Skipped];
        var live = filters.Nin("state", terminalStates);
        if (limit <= 0)
        {
            return (await _occurrences.Find(scoped & live).ToListAsync()).Select(OccurrenceDocuments.ToOccurrence).ToArray();
        }

        var terminal = filters.In("state", terminalStates);
        var legacy = filters.Eq("claimOrder", BsonNull.Value);
        var newest = await _occurrences.Find(scoped & terminal & !legacy)
            .Sort(Builders<BsonDocument>.Sort.Descending("claimOrder").Ascending("_id")).Limit(limit).ToListAsync();

        // Read live rows last so a re-armed occurrence wins over the earlier terminal copy. Legacy terminal rows
        // were not backfilled by the claim path and need to be merged by their original timestamps.
        var current = await _occurrences.Find(scoped & (live | (terminal & legacy))).ToListAsync();
        return OccurrenceSnapshotWindow.Select(current.Concat(newest).Select(OccurrenceDocuments.ToOccurrence).DistinctBy(occurrence => occurrence.Id), limit);
    }

    /// <inheritdoc/>
    public async Task<OccurrenceWakeState> GetWakeState(TriggerId trigger, DateTimeOffset now)
    {
        var filters = Builders<BsonDocument>.Filter;
        var filter = filters.Eq("trigger", trigger.Value) & filters.In("state", [(int)OccurrenceState.Pending, (int)OccurrenceState.Leased]);
        var documents = await _occurrences.Find(filter).ToListAsync();
        return OccurrenceWakeState.From(documents.Select(OccurrenceDocuments.ToOccurrence), now);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Occurrence>> GetExhaustedLeases(TriggerId trigger, DateTimeOffset now, int maxAttempts, int limit)
    {
        if (limit <= 0)
        {
            return [];
        }

        var filters = Builders<BsonDocument>.Filter;
        var filter = filters.Eq("trigger", trigger.Value) & filters.Eq("state", (int)OccurrenceState.Leased) &
            filters.Lte("expiry", now.UtcTicks) & filters.Gte("attempts", maxAttempts);
        var documents = await _occurrences.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending("expiry").Ascending("_id")).Limit(limit).ToListAsync();
        return documents.Select(OccurrenceDocuments.ToOccurrence).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Occurrence>> GetPageForTrigger(TriggerId trigger, OccurrenceId? after, int pageSize)
    {
        if (pageSize <= 0)
        {
            return [];
        }

        var filters = Builders<BsonDocument>.Filter;
        var filter = filters.Eq("trigger", trigger.Value);
        if (after is not null)
        {
            filter &= filters.Gt("_id", after.Value);
        }

        var documents = await _occurrences.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).Limit(pageSize).ToListAsync();
        return documents.Select(OccurrenceDocuments.ToOccurrence).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Occurrence>> Claim(TriggerId trigger, string worker, DateTimeOffset now, TimeSpan duration, int max, int maxInFlight)
    {
        // A claim whose reply is lost is not detected here: the commit stands, the occurrence stays Leased
        // for the unreachable worker, and it is reclaimed through OccurrenceClaimSelection once the lease expires.
        // The reclaim increments the epoch, so a late completion from the first claim is fenced out.
        await EnsureIndexes();
        await EnsureFence(trigger);
        await BackfillClaimOrder(trigger);
        using var admission = database.Admit();
        using var session = await database.GetNativeClient().StartSessionAsync();
        try
        {
            session.StartTransaction(new TransactionOptions(readConcern: ReadConcern.Snapshot));

            // Avoid snapshot write skew when two workers claim different pending rows.
            await _fences.UpdateOneAsync(session, Id(trigger.Value), Builders<BsonDocument>.Update.Inc("version", 1L));
            var candidates = await ReadClaimCandidates(session, trigger, now, (max, maxInFlight));
            var claimed = new List<Occurrence>();
            foreach (var occurrence in candidates)
            {
                var next = occurrence with { State = OccurrenceState.Leased, Epoch = occurrence.Epoch + 1, Attempts = occurrence.Attempts + 1, Owner = worker, LeaseExpiry = now.Add(duration), NextAttempt = null };
                var update = Builders<BsonDocument>.Update.Set("state", (int)next.State).Set("epoch", next.Epoch).Set("attempts", next.Attempts)
                    .Set("owner", worker).Set("expiry", next.LeaseExpiry.Value.UtcTicks).Set("nextAttempt", BsonNull.Value)
                    .Set("claimOrder", OccurrenceClaimSelection.OrderOf(occurrence).UtcTicks);
                await _occurrences.UpdateOneAsync(session, Id(occurrence.Id.Value) & Builders<BsonDocument>.Filter.Eq("epoch", occurrence.Epoch), update);
                claimed.Add(next);
            }

            await session.CommitTransactionAsync();
            return claimed.ToArray();
        }
        catch (MongoException error) when (error.HasErrorLabel("TransientTransactionError"))
        {
            await Abort(session);
            return [];
        }
        catch
        {
            await Abort(session);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<OccurrenceLeaseResult> Renew(LeaseToken token, DateTimeOffset expiry) => Transition(token, Builders<BsonDocument>.Update.Set("expiry", expiry.UtcTicks));

    /// <inheritdoc/>
    public async Task<OccurrenceLeaseResult> Complete(LeaseToken token)
    {
        var result = await Transition(token, Builders<BsonDocument>.Update.Set("state", (int)OccurrenceState.Completed).Set("owner", BsonNull.Value).Set("expiry", BsonNull.Value));
        if (result == OccurrenceLeaseResult.Updated)
        {
            return result;
        }

        var existing = await Get(token.OccurrenceId);
        return existing?.State == OccurrenceState.Completed && existing.Epoch == token.Epoch ? OccurrenceLeaseResult.AlreadyCompleted : OccurrenceLeaseResult.OccurrenceLeaseLost;
    }

    /// <inheritdoc/>
    public Task<OccurrenceLeaseResult> Fail(LeaseToken token, string error, DateTimeOffset? nextAttempt) => Transition(
        token,
        Builders<BsonDocument>.Update.Set("state", (int)(nextAttempt.HasValue ? OccurrenceState.Pending : OccurrenceState.Quarantined))
            .Set("owner", BsonNull.Value).Set("expiry", BsonNull.Value).Set("lastError", error).Set("nextAttempt", OccurrenceDocuments.Ticks(nextAttempt)));

    /// <inheritdoc/>
    public async Task<bool> RetryQuarantined(OccurrenceId id)
    {
        var result = await _occurrences.UpdateOneAsync(
            Id(id.Value) & Builders<BsonDocument>.Filter.Eq("state", (int)OccurrenceState.Quarantined),
            Builders<BsonDocument>.Update.Set("state", (int)OccurrenceState.Pending).Set("attempts", 0).Set("nextAttempt", BsonNull.Value));
        return result.ModifiedCount == 1;
    }

    static FilterDefinition<BsonDocument> Id(string id) => Builders<BsonDocument>.Filter.Eq("_id", id);

    static async Task Abort(IClientSessionHandle session)
    {
        if (session.IsInTransaction)
        {
            await session.AbortTransactionAsync();
        }
    }

    async Task<OccurrenceLeaseResult> Transition(LeaseToken token, UpdateDefinition<BsonDocument> update)
    {
        var filter = Id(token.OccurrenceId.Value) & Builders<BsonDocument>.Filter.Eq("epoch", token.Epoch) & Builders<BsonDocument>.Filter.Eq("state", (int)OccurrenceState.Leased);
        var result = await _occurrences.UpdateOneAsync(filter, update);
        return result.MatchedCount == 1 ? OccurrenceLeaseResult.Updated : OccurrenceLeaseResult.OccurrenceLeaseLost;
    }

    Task EnsureIndexes() => _occurrences.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray());

    async Task EnsureFence(TriggerId trigger)
    {
        try
        {
            await _fences.UpdateOneAsync(Id(trigger.Value), Builders<BsonDocument>.Update.SetOnInsert("version", 0L), new UpdateOptions { IsUpsert = true });
        }
        catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            if (!await _fences.Find(Id(trigger.Value)).AnyAsync())
            {
                throw;
            }
        }
    }
}
