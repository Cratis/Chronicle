// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.InMemory.ScheduledAppends;

/// <summary>
/// Stores the scheduled appends of one namespace within this process.
/// </summary>
public class ScheduledAppendsStorage : IScheduledAppendsStorage
{
    readonly Dictionary<(string EventSequenceId, string Key), ScheduledAppend> _schedules = [];
    readonly Lock _lock = new();

    /// <inheritdoc/>
    public Task<ScheduleResult> Schedule(ScheduledAppend schedule)
    {
        lock (_lock)
        {
            var id = (schedule.EventSequenceId, schedule.Key);
            if (!_schedules.TryGetValue(id, out var existing))
            {
                _schedules[id] = Pending(schedule, 1);
                return Task.FromResult(new ScheduleResult(ScheduleOutcome.Scheduled, 1));
            }

            if (existing.State == ScheduledAppendState.Delivering)
            {
                return Task.FromResult(new ScheduleResult(ScheduleOutcome.Delivering, existing.Revision));
            }

            if (existing.State == ScheduledAppendState.Pending && existing.Fingerprint == schedule.Fingerprint)
            {
                return Task.FromResult(new ScheduleResult(ScheduleOutcome.AlreadyScheduled, existing.Revision));
            }

            var revision = existing.Revision + 1;
            _schedules[id] = Pending(schedule, revision);
            return Task.FromResult(new ScheduleResult(ScheduleOutcome.Scheduled, revision));
        }
    }

    /// <inheritdoc/>
    public Task<CancelResult> Cancel(string eventSequenceId, string key, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (!_schedules.TryGetValue((eventSequenceId, key), out var existing))
            {
                return Task.FromResult(new CancelResult(CancelOutcome.NotFound, null));
            }

            if (existing.State != ScheduledAppendState.Pending)
            {
                return Task.FromResult(new CancelResult(CancelOutcome.NotPending, existing.State));
            }

            _schedules[(eventSequenceId, key)] = existing with { State = ScheduledAppendState.Cancelled, EndedAt = now, NextAttempt = null };
            return Task.FromResult(new CancelResult(CancelOutcome.Cancelled, ScheduledAppendState.Cancelled));
        }
    }

    /// <inheritdoc/>
    public Task<ScheduledAppend?> Get(string eventSequenceId, string key)
    {
        lock (_lock)
        {
            return Task.FromResult(_schedules.GetValueOrDefault((eventSequenceId, key)));
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ScheduledAppend>> GetMany(string eventSequenceId, string? eventSourceId, ScheduledAppendState? state, int limit)
    {
        lock (_lock)
        {
            return Task.FromResult<IEnumerable<ScheduledAppend>>(_schedules.Values
                .Where(_ => _.EventSequenceId == eventSequenceId
                    && (eventSourceId is null || _.EventSourceId == eventSourceId)
                    && (state is null || _.State == state))
                .OrderBy(_ => _.Due)
                .ThenBy(_ => _.Key, StringComparer.Ordinal)
                .Take(limit)
                .ToArray());
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ScheduledAppend>> GetDue(DateTimeOffset now, int limit)
    {
        lock (_lock)
        {
            return Task.FromResult<IEnumerable<ScheduledAppend>>(_schedules.Values
                .Where(_ => IsDue(_, now))
                .OrderBy(_ => _.State == ScheduledAppendState.Pending ? _.NextAttempt : _.LeaseExpiry)
                .Take(limit)
                .ToArray());
        }
    }

    /// <inheritdoc/>
    public Task<DateTimeOffset?> GetNextDue()
    {
        lock (_lock)
        {
            return Task.FromResult(_schedules.Values
                .Where(_ => _.IsOutstanding)
                .Select(_ => _.State == ScheduledAppendState.Pending ? _.NextAttempt : _.LeaseExpiry)
                .Where(_ => _.HasValue)
                .Min());
        }
    }

    /// <inheritdoc/>
    public Task<bool> TryClaim(ScheduledAppend schedule, DateTimeOffset now, DateTimeOffset leaseExpiry)
    {
        lock (_lock)
        {
            var id = (schedule.EventSequenceId, schedule.Key);
            if (!_schedules.TryGetValue(id, out var current) || current.Revision != schedule.Revision || !IsDue(current, now))
            {
                return Task.FromResult(false);
            }

            _schedules[id] = current with { State = ScheduledAppendState.Delivering, LeaseExpiry = leaseExpiry };
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<bool> MarkDelivered(string eventSequenceId, string key, long revision, ulong sequenceNumber, DateTimeOffset deliveredAt)
    {
        lock (_lock)
        {
            if (!_schedules.TryGetValue((eventSequenceId, key), out var current) || current.Revision != revision || current.State != ScheduledAppendState.Delivering)
            {
                return Task.FromResult(false);
            }

            _schedules[(eventSequenceId, key)] = current with
            {
                State = ScheduledAppendState.Delivered,
                EndedAt = deliveredAt,
                SequenceNumber = sequenceNumber,
                LeaseExpiry = null,
                NextAttempt = null
            };
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<bool> RecordRefusal(string eventSequenceId, string key, long revision, string error, DateTimeOffset? nextAttempt, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (GetClaimed(eventSequenceId, key, revision) is not { } current)
            {
                return Task.FromResult(false);
            }

            _schedules[(eventSequenceId, key)] = current with
            {
                State = nextAttempt is null ? ScheduledAppendState.Failed : ScheduledAppendState.Pending,
                Attempts = current.Attempts + 1,
                LastError = error,
                LeaseExpiry = null,
                NextAttempt = nextAttempt,
                EndedAt = nextAttempt is null ? now : null
            };
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<bool> Postpone(string eventSequenceId, string key, long revision, string reason, DateTimeOffset nextAttempt, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (GetClaimed(eventSequenceId, key, revision) is not { } current)
            {
                return Task.FromResult(false);
            }

            _schedules[(eventSequenceId, key)] = current with
            {
                State = ScheduledAppendState.Pending,
                LastError = reason,
                LeaseExpiry = null,
                NextAttempt = nextAttempt
            };
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<int> Purge(DateTimeOffset endedBefore)
    {
        lock (_lock)
        {
            var ended = _schedules.Where(_ => !_.Value.IsOutstanding && _.Value.EndedAt < endedBefore).Select(_ => _.Key).ToArray();
            foreach (var id in ended)
            {
                _schedules.Remove(id);
            }

            return Task.FromResult(ended.Length);
        }
    }

    /// <summary>
    /// Schedules several appends all or none: when any key is being delivered, nothing is written.
    /// </summary>
    /// <param name="schedules">The schedules.</param>
    /// <returns>The outcome of each schedule in order, or the keys being delivered.</returns>
    internal (IReadOnlyList<ScheduleResult>? Results, IReadOnlyList<string> Delivering) TryScheduleAll(IReadOnlyList<ScheduledAppend> schedules)
    {
        lock (_lock)
        {
            var delivering = schedules
                .Where(schedule => _schedules.TryGetValue((schedule.EventSequenceId, schedule.Key), out var existing) && existing.State == ScheduledAppendState.Delivering)
                .Select(schedule => schedule.Key)
                .ToArray();
            if (delivering.Length > 0)
            {
                return (null, delivering);
            }

            var results = new List<ScheduleResult>();
            foreach (var schedule in schedules)
            {
                var id = (schedule.EventSequenceId, schedule.Key);
                if (!_schedules.TryGetValue(id, out var existing))
                {
                    _schedules[id] = Pending(schedule, 1);
                    results.Add(new(ScheduleOutcome.Scheduled, 1));
                }
                else if (existing.State == ScheduledAppendState.Pending && existing.Fingerprint == schedule.Fingerprint)
                {
                    results.Add(new(ScheduleOutcome.AlreadyScheduled, existing.Revision));
                }
                else
                {
                    var revision = existing.Revision + 1;
                    _schedules[id] = Pending(schedule, revision);
                    results.Add(new(ScheduleOutcome.Scheduled, revision));
                }
            }

            return (results, []);
        }
    }

    static bool IsDue(ScheduledAppend schedule, DateTimeOffset now) => schedule.State switch
    {
        ScheduledAppendState.Pending => schedule.NextAttempt <= now,
        ScheduledAppendState.Delivering => schedule.LeaseExpiry <= now,
        _ => false
    };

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

    ScheduledAppend? GetClaimed(string eventSequenceId, string key, long revision) =>
        _schedules.TryGetValue((eventSequenceId, key), out var current) && current.Revision == revision && current.State == ScheduledAppendState.Delivering
            ? current
            : null;
}
