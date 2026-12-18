// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;

/// <summary>
/// Stores the scheduled appends of a namespace in its database, one row for the latest revision of each key. Every transition is
/// a conditional update on the revision and state it was read at, so concurrent writers cannot both win.
/// </summary>
/// <param name="open">Opens a fresh context for each operation.</param>
/// <typeparam name="TContext">The owning database context.</typeparam>
public class ScheduledAppendsStorage<TContext>(Func<Task<DbContextScope<TContext>>> open) : IScheduledAppendsStorage
    where TContext : DbContext
{
    const int MaxContention = 8;

    /// <inheritdoc/>
    public async Task<ScheduleResult> Schedule(ScheduledAppend schedule)
    {
        var id = ScheduledAppendEntry.Identity(schedule.EventSequenceId, schedule.Key);
        for (var attempt = 0; attempt < MaxContention; attempt++)
        {
            await using var scope = await open();
            var rows = scope.DbContext.Set<ScheduledAppendEntry>();
            var existing = await rows.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id);
            if (existing is null)
            {
                try
                {
                    rows.Add(ScheduledAppendEntry.From(Pending(schedule, 1)));
                    await scope.DbContext.SaveChangesAsync();
                    return new(ScheduleOutcome.Scheduled, 1);
                }
                catch (Exception error) when (StorageWriteConflicts.IsUnique(error))
                {
                    continue;
                }
            }

            var current = existing.ToSchedule();
            if (current.State == ScheduledAppendState.Delivering)
            {
                return new(ScheduleOutcome.Delivering, current.Revision);
            }

            if (current.State == ScheduledAppendState.Pending && current.Fingerprint == schedule.Fingerprint)
            {
                return new(ScheduleOutcome.AlreadyScheduled, current.Revision);
            }

            var revision = current.Revision + 1;
            var replacement = ScheduledAppendEntry.From(Pending(schedule, revision));
            var expectedState = existing.State;
            var expectedRevision = existing.Revision;
            var updated = await rows
                .Where(row => row.Id == id && row.Revision == expectedRevision && row.State == expectedState)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(row => row.EventSource, replacement.EventSource)
                    .SetProperty(row => row.Revision, replacement.Revision)
                    .SetProperty(row => row.State, replacement.State)
                    .SetProperty(row => row.Due, replacement.Due)
                    .SetProperty(row => row.NextAttempt, replacement.NextAttempt)
                    .SetProperty(row => row.Expiry, replacement.Expiry)
                    .SetProperty(row => row.EndedAt, replacement.EndedAt)
                    .SetProperty(row => row.Data, replacement.Data));
            if (updated == 1)
            {
                return new(ScheduleOutcome.Scheduled, revision);
            }
        }

        throw new InvalidOperationException($"The schedule '{schedule.Key}' kept changing while it was being scheduled.");
    }

    /// <inheritdoc/>
    public async Task<CancelResult> Cancel(string eventSequenceId, string key, DateTimeOffset now)
    {
        var id = ScheduledAppendEntry.Identity(eventSequenceId, key);
        await using var scope = await open();
        var rows = scope.DbContext.Set<ScheduledAppendEntry>();
        var ended = now.UtcTicks;
        var cancelled = await rows
            .Where(row => row.Id == id && row.State == ScheduledAppendState.Pending)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.State, ScheduledAppendState.Cancelled)
                .SetProperty(row => row.NextAttempt, (long?)null)
                .SetProperty(row => row.EndedAt, ended));
        if (cancelled == 1)
        {
            return new(CancelOutcome.Cancelled, ScheduledAppendState.Cancelled);
        }

        var existing = await rows.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id);
        return existing is null ? new(CancelOutcome.NotFound, null) : new(CancelOutcome.NotPending, existing.State);
    }

    /// <inheritdoc/>
    public async Task<ScheduledAppend?> Get(string eventSequenceId, string key)
    {
        var id = ScheduledAppendEntry.Identity(eventSequenceId, key);
        await using var scope = await open();
        var row = await scope.DbContext.Set<ScheduledAppendEntry>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id);
        return row?.ToSchedule();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScheduledAppend>> GetMany(string eventSequenceId, string? eventSourceId, ScheduledAppendState? state, int limit)
    {
        var sequence = ScheduledAppendEntry.StorageIdentity(eventSequenceId);
        var source = eventSourceId is null ? null : ScheduledAppendEntry.StorageIdentity(eventSourceId);
        await using var scope = await open();
        var rows = await scope.DbContext.Set<ScheduledAppendEntry>().AsNoTracking()
            .Where(row => row.EventSequence == sequence && (source == null || row.EventSource == source) && (state == null || row.State == state))
            .OrderBy(row => row.Due).ThenBy(row => row.Id)
            .Take(limit)
            .ToListAsync();
        return rows.Select(row => row.ToSchedule()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScheduledAppend>> GetDue(DateTimeOffset now, int limit)
    {
        var ticks = now.UtcTicks;
        await using var scope = await open();
        var rows = await scope.DbContext.Set<ScheduledAppendEntry>().AsNoTracking()
            .Where(row => (row.State == ScheduledAppendState.Pending && row.NextAttempt <= ticks) || (row.State == ScheduledAppendState.Delivering && row.Expiry <= ticks))
            .OrderBy(row => row.State == ScheduledAppendState.Pending ? row.NextAttempt : row.Expiry)
            .Take(limit)
            .ToListAsync();
        return rows.Select(row => row.ToSchedule()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetNextDue()
    {
        await using var scope = await open();
        var rows = scope.DbContext.Set<ScheduledAppendEntry>().AsNoTracking();
        var pending = await rows.Where(row => row.State == ScheduledAppendState.Pending && row.NextAttempt != null).MinAsync(row => row.NextAttempt);
        var claimed = await rows.Where(row => row.State == ScheduledAppendState.Delivering && row.Expiry != null).MinAsync(row => row.Expiry);
        var earliest = new[] { pending, claimed }.Where(_ => _.HasValue).Select(_ => _!.Value).DefaultIfEmpty(-1).Min();
        return earliest < 0 ? null : new DateTimeOffset(earliest, TimeSpan.Zero);
    }

    /// <inheritdoc/>
    public async Task<bool> TryClaim(ScheduledAppend schedule, DateTimeOffset now, DateTimeOffset leaseExpiry)
    {
        var id = ScheduledAppendEntry.Identity(schedule.EventSequenceId, schedule.Key);
        var ticks = now.UtcTicks;
        var expiry = leaseExpiry.UtcTicks;
        await using var scope = await open();
        var claimed = await scope.DbContext.Set<ScheduledAppendEntry>()
            .Where(row => row.Id == id && row.Revision == schedule.Revision
                && ((row.State == ScheduledAppendState.Pending && row.NextAttempt <= ticks) || (row.State == ScheduledAppendState.Delivering && row.Expiry <= ticks)))
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.State, ScheduledAppendState.Delivering)
                .SetProperty(row => row.Expiry, expiry));
        return claimed == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> MarkDelivered(string eventSequenceId, string key, long revision, ulong sequenceNumber, DateTimeOffset deliveredAt)
    {
        var id = ScheduledAppendEntry.Identity(eventSequenceId, key);
        await using var scope = await open();
        var rows = scope.DbContext.Set<ScheduledAppendEntry>();
        var row = await rows.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id && row.Revision == revision && row.State == ScheduledAppendState.Delivering);
        if (row is null)
        {
            return false;
        }

        var delivered = row.ToSchedule() with
        {
            State = ScheduledAppendState.Delivered,
            EndedAt = deliveredAt,
            SequenceNumber = sequenceNumber,
            LeaseExpiry = null,
            NextAttempt = null
        };
        return await Conclude(rows, id, revision, delivered);
    }

    /// <inheritdoc/>
    public async Task<bool> RecordRefusal(string eventSequenceId, string key, long revision, string error, DateTimeOffset? nextAttempt, DateTimeOffset now)
    {
        var id = ScheduledAppendEntry.Identity(eventSequenceId, key);
        await using var scope = await open();
        var rows = scope.DbContext.Set<ScheduledAppendEntry>();
        var row = await rows.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id && row.Revision == revision && row.State == ScheduledAppendState.Delivering);
        if (row is null)
        {
            return false;
        }

        var refused = row.ToSchedule() with
        {
            State = nextAttempt is null ? ScheduledAppendState.Failed : ScheduledAppendState.Pending,
            Attempts = row.ToSchedule().Attempts + 1,
            LastError = error,
            LeaseExpiry = null,
            NextAttempt = nextAttempt,
            EndedAt = nextAttempt is null ? now : null
        };
        return await Conclude(rows, id, revision, refused);
    }

    /// <inheritdoc/>
    public async Task<bool> Postpone(string eventSequenceId, string key, long revision, string reason, DateTimeOffset nextAttempt, DateTimeOffset now)
    {
        var id = ScheduledAppendEntry.Identity(eventSequenceId, key);
        await using var scope = await open();
        var claimed = scope.DbContext.Set<ScheduledAppendEntry>()
            .Where(row => row.Id == id && row.Revision == revision && row.State == ScheduledAppendState.Delivering);
        var existing = await claimed.AsNoTracking().SingleOrDefaultAsync();
        if (existing is null)
        {
            return false;
        }

        var postponed = ScheduledAppendEntry.From(existing.ToSchedule() with
        {
            State = ScheduledAppendState.Pending,
            LastError = reason,
            LeaseExpiry = null,
            NextAttempt = nextAttempt
        });
        var updated = await claimed.ExecuteUpdateAsync(set => set
            .SetProperty(row => row.State, postponed.State)
            .SetProperty(row => row.NextAttempt, postponed.NextAttempt)
            .SetProperty(row => row.Expiry, postponed.Expiry)
            .SetProperty(row => row.Data, postponed.Data));
        return updated == 1;
    }

    /// <inheritdoc/>
    public async Task<int> Purge(DateTimeOffset endedBefore)
    {
        var ticks = endedBefore.UtcTicks;
        await using var scope = await open();
        return await scope.DbContext.Set<ScheduledAppendEntry>()
            .Where(row => (row.State == ScheduledAppendState.Delivered || row.State == ScheduledAppendState.Cancelled || row.State == ScheduledAppendState.Failed) && row.EndedAt < ticks)
            .ExecuteDeleteAsync();
    }

    /// <summary>
    /// Schedules an append on a context whose transaction the caller owns: a new key is added to the context and saved with the caller's
    /// changes, a pending or ended key is replaced by a conditional update that joins the transaction.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="schedule">The schedule.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the key changed between the read and the update.</exception>
    internal static async Task<ScheduleResult> ScheduleWithin(TContext context, ScheduledAppend schedule)
    {
        var id = ScheduledAppendEntry.Identity(schedule.EventSequenceId, schedule.Key);
        var rows = context.Set<ScheduledAppendEntry>();
        var existing = await rows.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id);
        if (existing is null)
        {
            rows.Add(ScheduledAppendEntry.From(Pending(schedule, 1)));
            return new(ScheduleOutcome.Scheduled, 1);
        }

        var current = existing.ToSchedule();
        if (current.State == ScheduledAppendState.Delivering)
        {
            return new(ScheduleOutcome.Delivering, current.Revision);
        }

        if (current.State == ScheduledAppendState.Pending && current.Fingerprint == schedule.Fingerprint)
        {
            return new(ScheduleOutcome.AlreadyScheduled, current.Revision);
        }

        var revision = current.Revision + 1;
        var replacement = ScheduledAppendEntry.From(Pending(schedule, revision));
        var expectedState = existing.State;
        var expectedRevision = existing.Revision;
        var updated = await rows
            .Where(row => row.Id == id && row.Revision == expectedRevision && row.State == expectedState)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.EventSource, replacement.EventSource)
                .SetProperty(row => row.Revision, replacement.Revision)
                .SetProperty(row => row.State, replacement.State)
                .SetProperty(row => row.Due, replacement.Due)
                .SetProperty(row => row.NextAttempt, replacement.NextAttempt)
                .SetProperty(row => row.Expiry, replacement.Expiry)
                .SetProperty(row => row.EndedAt, replacement.EndedAt)
                .SetProperty(row => row.Data, replacement.Data));
        return updated == 1
            ? new(ScheduleOutcome.Scheduled, revision)
            : throw new InvalidOperationException($"The schedule '{schedule.Key}' changed while it was being scheduled with an append.");
    }

    static async Task<bool> Conclude(DbSet<ScheduledAppendEntry> rows, string id, long revision, ScheduledAppend concluded)
    {
        var entry = ScheduledAppendEntry.From(concluded);
        var updated = await rows
            .Where(row => row.Id == id && row.Revision == revision && row.State == ScheduledAppendState.Delivering)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.State, entry.State)
                .SetProperty(row => row.NextAttempt, entry.NextAttempt)
                .SetProperty(row => row.Expiry, entry.Expiry)
                .SetProperty(row => row.EndedAt, entry.EndedAt)
                .SetProperty(row => row.Data, entry.Data));
        return updated == 1;
    }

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
}
