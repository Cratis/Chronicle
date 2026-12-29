// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends;

/// <summary>
/// Stores the scheduled appends of a namespace in its database, one document for the latest revision of each key.
/// </summary>
/// <param name="database">The namespace database.</param>
public class ScheduledAppendsStorage(IMongoDatabase database) : IScheduledAppendsStorage
{
    const int MaxContention = 8;
    static readonly FilterDefinitionBuilder<BsonDocument> _filters = Builders<BsonDocument>.Filter;
    readonly IMongoCollection<BsonDocument> _schedules = database.GetCollection<BsonDocument>(WellKnownCollectionNames.ScheduledAppends);
    int _indexed;

    /// <inheritdoc/>
    public async Task<ScheduleResult> Schedule(ScheduledAppend schedule)
    {
        await EnsureIndexes();
        var id = ScheduledAppendDocuments.Id(schedule.EventSequenceId, schedule.Key);

        for (var attempt = 0; attempt < MaxContention; attempt++)
        {
            var existing = await _schedules.Find(_filters.Eq("_id", id)).FirstOrDefaultAsync();
            if (existing is null)
            {
                try
                {
                    await _schedules.InsertOneAsync(ScheduledAppendDocuments.From(Pending(schedule, 1)));
                    return new(ScheduleOutcome.Scheduled, 1);
                }
                catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
                {
                    continue;
                }
            }

            var current = ScheduledAppendDocuments.To(existing);
            if (current.State == ScheduledAppendState.Delivering)
            {
                return new(ScheduleOutcome.Delivering, current.Revision);
            }

            if (current.State == ScheduledAppendState.Pending && current.Fingerprint == schedule.Fingerprint)
            {
                return new(ScheduleOutcome.AlreadyScheduled, current.Revision);
            }

            var revision = current.Revision + 1;
            var replaced = await _schedules.ReplaceOneAsync(
                _filters.Eq("_id", id) & _filters.Eq("revision", current.Revision) & _filters.Eq("state", (int)current.State),
                ScheduledAppendDocuments.From(Pending(schedule, revision)));
            if (replaced.ModifiedCount == 1)
            {
                return new(ScheduleOutcome.Scheduled, revision);
            }
        }

        throw new InvalidOperationException($"The schedule '{schedule.Key}' kept changing while it was being scheduled.");
    }

    /// <inheritdoc/>
    public async Task<CancelResult> Cancel(string eventSequenceId, string key, DateTimeOffset now)
    {
        var id = ScheduledAppendDocuments.Id(eventSequenceId, key);
        var cancelled = await _schedules.UpdateOneAsync(
            _filters.Eq("_id", id) & _filters.Eq("state", (int)ScheduledAppendState.Pending),
            Builders<BsonDocument>.Update
                .Set("state", (int)ScheduledAppendState.Cancelled)
                .Set("endedAt", now.UtcTicks)
                .Set("nextAttempt", BsonNull.Value));
        if (cancelled.ModifiedCount == 1)
        {
            return new(CancelOutcome.Cancelled, ScheduledAppendState.Cancelled);
        }

        // Not read as Get does: a majority read, or one from a secondary, can lag the state this cancel was just refused by.
        var existing = await Read(_schedules.WithReadPreference(ReadPreference.Primary).WithReadConcern(ReadConcern.Local), eventSequenceId, key);
        return existing is null ? new(CancelOutcome.NotFound, null) : new(CancelOutcome.NotPending, existing.State);
    }

    /// <inheritdoc/>
    public async Task<ScheduledAppend?> Get(string eventSequenceId, string key)
    {
        // Read as events are: an append whose acknowledgment was lost derives its outcome from this, which a stale read would falsify.
        var consistency = EventDataConsistency.ResolveCollection(database.GetNativeClient().Settings);
        return await Read(_schedules.WithReadPreference(consistency.ReadPreference).WithReadConcern(consistency.ReadConcern), eventSequenceId, key);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScheduledAppend>> GetMany(string eventSequenceId, string? eventSourceId, ScheduledAppendState? state, int limit)
    {
        var filter = _filters.Eq("eventSequenceId", eventSequenceId);
        if (eventSourceId is not null)
        {
            filter &= _filters.Eq("eventSourceId", eventSourceId);
        }

        if (state is { } value)
        {
            filter &= _filters.Eq("state", (int)value);
        }

        var documents = await _schedules.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending("due").Ascending("key")).Limit(limit).ToListAsync();
        return documents.Select(ScheduledAppendDocuments.To).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScheduledAppend>> GetDue(DateTimeOffset now, int limit)
    {
        var documents = await _schedules.Find(Due(now)).Limit(limit).ToListAsync();
        return documents
            .Select(ScheduledAppendDocuments.To)
            .OrderBy(_ => _.State == ScheduledAppendState.Pending ? _.NextAttempt : _.LeaseExpiry)
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetNextDue()
    {
        var pending = await Earliest(_filters.Eq("state", (int)ScheduledAppendState.Pending), "nextAttempt");
        var claimed = await Earliest(_filters.Eq("state", (int)ScheduledAppendState.Delivering), "leaseExpiry");
        return new[] { pending, claimed }.Where(_ => _.HasValue).Min();
    }

    /// <inheritdoc/>
    public async Task<bool> TryClaim(ScheduledAppend schedule, DateTimeOffset now, DateTimeOffset leaseExpiry)
    {
        var id = ScheduledAppendDocuments.Id(schedule.EventSequenceId, schedule.Key);
        var claimed = await _schedules.UpdateOneAsync(
            _filters.Eq("_id", id) & _filters.Eq("revision", schedule.Revision) & Due(now),
            Builders<BsonDocument>.Update
                .Set("state", (int)ScheduledAppendState.Delivering)
                .Set("leaseExpiry", leaseExpiry.UtcTicks));
        return claimed.ModifiedCount == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> MarkDelivered(string eventSequenceId, string key, long revision, ulong sequenceNumber, DateTimeOffset deliveredAt)
    {
        var delivered = await _schedules.UpdateOneAsync(
            Claimed(eventSequenceId, key, revision),
            Builders<BsonDocument>.Update
                .Set("state", (int)ScheduledAppendState.Delivered)
                .Set("endedAt", deliveredAt.UtcTicks)
                .Set("sequenceNumber", (long)sequenceNumber)
                .Set("leaseExpiry", BsonNull.Value)
                .Set("nextAttempt", BsonNull.Value));
        return delivered.ModifiedCount == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> RecordRefusal(string eventSequenceId, string key, long revision, string error, DateTimeOffset? nextAttempt, DateTimeOffset now)
    {
        var refused = await _schedules.UpdateOneAsync(
            Claimed(eventSequenceId, key, revision),
            Builders<BsonDocument>.Update
                .Set("state", (int)(nextAttempt is null ? ScheduledAppendState.Failed : ScheduledAppendState.Pending))
                .Inc("attempts", 1)
                .Set("lastError", error)
                .Set("leaseExpiry", BsonNull.Value)
                .Set("nextAttempt", ScheduledAppendDocuments.Ticks(nextAttempt))
                .Set("endedAt", nextAttempt is null ? (BsonValue)now.UtcTicks : BsonNull.Value));
        return refused.ModifiedCount == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> Postpone(string eventSequenceId, string key, long revision, string reason, DateTimeOffset nextAttempt, DateTimeOffset now)
    {
        var postponed = await _schedules.UpdateOneAsync(
            Claimed(eventSequenceId, key, revision),
            Builders<BsonDocument>.Update
                .Set("state", (int)ScheduledAppendState.Pending)
                .Set("lastError", reason)
                .Set("leaseExpiry", BsonNull.Value)
                .Set("nextAttempt", nextAttempt.UtcTicks));
        return postponed.ModifiedCount == 1;
    }

    /// <inheritdoc/>
    public async Task<int> Purge(DateTimeOffset endedBefore)
    {
        var ended = _filters.In("state", new[] { (int)ScheduledAppendState.Delivered, (int)ScheduledAppendState.Cancelled, (int)ScheduledAppendState.Failed })
            & _filters.Lt("endedAt", endedBefore.UtcTicks);
        return (int)(await _schedules.DeleteManyAsync(ended)).DeletedCount;
    }

    /// <summary>
    /// Schedules an append inside a transaction the caller owns, in a single attempt: a conflicting write aborts the transaction and is the caller's to retry.
    /// </summary>
    /// <param name="session">The session whose transaction the write joins.</param>
    /// <param name="schedule">The schedule.</param>
    /// <returns>The outcome.</returns>
    internal async Task<ScheduleResult> ScheduleInTransaction(IClientSessionHandle session, ScheduledAppend schedule)
    {
        var id = ScheduledAppendDocuments.Id(schedule.EventSequenceId, schedule.Key);
        var existing = await _schedules.Find(session, _filters.Eq("_id", id)).FirstOrDefaultAsync();
        if (existing is null)
        {
            await _schedules.InsertOneAsync(session, ScheduledAppendDocuments.From(Pending(schedule, 1)));
            return new(ScheduleOutcome.Scheduled, 1);
        }

        var current = ScheduledAppendDocuments.To(existing);
        if (current.State == ScheduledAppendState.Delivering)
        {
            return new(ScheduleOutcome.Delivering, current.Revision);
        }

        if (current.State == ScheduledAppendState.Pending && current.Fingerprint == schedule.Fingerprint)
        {
            return new(ScheduleOutcome.AlreadyScheduled, current.Revision);
        }

        var revision = current.Revision + 1;
        await _schedules.ReplaceOneAsync(
            session,
            _filters.Eq("_id", id) & _filters.Eq("revision", current.Revision) & _filters.Eq("state", (int)current.State),
            ScheduledAppendDocuments.From(Pending(schedule, revision)));
        return new(ScheduleOutcome.Scheduled, revision);
    }

    /// <summary>
    /// Creates the indexes of the collection. DDL cannot run in a transaction, so a caller that schedules in one calls this first.
    /// </summary>
    /// <returns>An awaitable task.</returns>
    internal Task EnsureIndexesCreated() => EnsureIndexes();

    static async Task<ScheduledAppend?> Read(IMongoCollection<BsonDocument> schedules, string eventSequenceId, string key)
    {
        var document = await schedules.Find(_filters.Eq("_id", ScheduledAppendDocuments.Id(eventSequenceId, key))).FirstOrDefaultAsync();
        return document is null ? null : ScheduledAppendDocuments.To(document);
    }

    static FilterDefinition<BsonDocument> Claimed(string eventSequenceId, string key, long revision) =>
        _filters.Eq("_id", ScheduledAppendDocuments.Id(eventSequenceId, key))
        & _filters.Eq("revision", revision)
        & _filters.Eq("state", (int)ScheduledAppendState.Delivering);

    static FilterDefinition<BsonDocument> Due(DateTimeOffset now) =>
        (_filters.Eq("state", (int)ScheduledAppendState.Pending) & _filters.Lte("nextAttempt", now.UtcTicks))
        | (_filters.Eq("state", (int)ScheduledAppendState.Delivering) & _filters.Lte("leaseExpiry", now.UtcTicks));

    static ScheduledAppend Pending(ScheduledAppend schedule, long revision) => schedule with
    {
        Revision = revision,
        State = ScheduledAppendState.Pending,
        Attempts = 0,
        NextAttempt = schedule.Due,
        LeaseExpiry = null,
        EndedAt = null,
        SequenceNumber = null,
        LastError = null
    };

    async Task<DateTimeOffset?> Earliest(FilterDefinition<BsonDocument> filter, string field)
    {
        var document = await _schedules.Find(filter).Sort(Builders<BsonDocument>.Sort.Ascending(field)).Limit(1).FirstOrDefaultAsync();
        return document?[field].IsBsonNull != false ? null : new DateTimeOffset(document[field].ToInt64(), TimeSpan.Zero);
    }

    async Task EnsureIndexes()
    {
        if (Interlocked.Exchange(ref _indexed, 1) == 1)
        {
            return;
        }

        await _schedules.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("state").Ascending("nextAttempt"), new CreateIndexOptions { Name = "state-nextAttempt" }),
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("state").Ascending("leaseExpiry"), new CreateIndexOptions { Name = "state-leaseExpiry" }),
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("eventSequenceId").Ascending("eventSourceId").Ascending("due"), new CreateIndexOptions { Name = "sequence-source-due" })
        ]);
    }
}
