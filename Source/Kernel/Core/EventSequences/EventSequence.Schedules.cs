// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    static readonly TimeSpan[] _scheduledWakeRetryDelays = [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(200)];

    Task _scheduledAppendsArming = Task.CompletedTask;

    /// <summary>
    /// Gets the most recent arming of the scheduled appends, which runs detached from the append that started it.
    /// </summary>
    internal Task ScheduledAppendsArming => _scheduledAppendsArming;

    /// <inheritdoc/>
    public async Task<AppendManyResult> AppendManyWithSchedules(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopes concurrencyScopes,
        IEnumerable<ScheduledAppendRequest> schedules)
    {
        var eventList = events.ToList();
        var requests = schedules.ToList();
        var refusal = new List<AppendError>();
        if (eventList.Count == 0)
        {
            refusal.Add(new("An append that carries scheduled appends must also carry at least one event."));
        }

        if (serviceProvider?.GetService(typeof(JsonSerializerOptions)) is not JsonSerializerOptions serializerOptions || _namespaceAppendStorage is not null || EventSequenceStorage is not IAppendWithSchedulesStorage)
        {
            return AppendManyResult.Failed(correlationId, [AppendError.SchedulesNotSupported]);
        }

        var preparer = new ScheduledAppendPreparer(EventTypesStorage, schemaCache, _eventSequenceKey.EventStore, serializerOptions, _timeProvider);
        var prepared = new List<Storage.ScheduledAppends.ScheduledAppend>();
        foreach (var request in requests)
        {
            var (schedule, errors) = await preparer.Prepare(_eventSequenceId.Value, request.Key, request.Due, request.Event, causation, causedBy, correlationId);
            if (schedule is null)
            {
                refusal.AddRange(errors.Select(error => new AppendError($"Scheduled append '{request.Key}': {error}")));
                continue;
            }

            prepared.Add(schedule);
        }

        if (prepared.Select(schedule => schedule.Key).Distinct(StringComparer.Ordinal).Count() != prepared.Count)
        {
            refusal.Add(new("A key can be scheduled only once in an append."));
        }

        if (refusal.Count > 0)
        {
            return AppendManyResult.Failed(correlationId, [AppendError.SchedulesRefused, .. refusal]);
        }

        var result = await AppendManyValidated(eventList, correlationId, causation, causedBy, concurrencyScopes, null, new ScheduledAppendBatch(prepared));
        if (result.IsSuccess)
        {
            // Not awaited: waking the scheduled appends can deliver a schedule that is already due, and delivery appends to this
            // event sequence. Awaiting it inside this turn would make the sequence wait on itself until the call times out (#6925).
            // The arming starts on this activation's scheduler, catches and logs its own failures, and the schedules are durable.
            _scheduledAppendsArming = ArmScheduledAppends();
        }

        return result;
    }

    /// <summary>
    /// Derives what the commit did with a schedule from what is stored for its key now.
    /// </summary>
    /// <param name="stored">The stored schedule, or null when none could be read.</param>
    /// <param name="attempted">The schedule as it was submitted.</param>
    /// <returns>The result, which says the outcome is unknown unless the stored schedule proves it.</returns>
    /// <remarks>
    /// Only the state of a schedule changes after it is stored; when it was scheduled, its payload and its revision stay. So a
    /// schedule that has ours was stored by this append. The correlation in the payload is not enough, because a caller can reuse it.
    /// An equal schedule from another append was there before this one only when it is the first revision: a later one can also have
    /// been scheduled after the schedule of this append ended.
    /// </remarks>
    static ScheduleAppendResult ResultOf(Storage.ScheduledAppends.ScheduledAppend? stored, Storage.ScheduledAppends.ScheduledAppend attempted)
    {
        if (stored is null || !string.Equals(stored.Fingerprint, attempted.Fingerprint, StringComparison.Ordinal))
        {
            return ScheduleAppendResult.Of(ScheduleAppendStatus.OutcomeUnknown, 0);
        }

        if (stored.ScheduledAt == attempted.ScheduledAt && string.Equals(stored.Payload, attempted.Payload, StringComparison.Ordinal))
        {
            return ScheduleAppendResult.Of(ScheduleAppendStatus.Scheduled, stored.Revision);
        }

        return stored.Revision == 1
            ? ScheduleAppendResult.Of(ScheduleAppendStatus.AlreadyScheduled, stored.Revision)
            : ScheduleAppendResult.Of(ScheduleAppendStatus.OutcomeUnknown, 0);
    }

    /// <summary>
    /// Wakes the scheduled appends of the namespace so its reminder and timer cover the schedules that were just committed. They are
    /// durable already; a failure here is retried briefly, then logged rather than failing an append that committed. It never throws,
    /// because nothing awaits it. The grain is resolved before the first await, so a retry still reaches it after this activation
    /// has been deactivated.
    /// </summary>
    /// <returns>An awaitable task.</returns>
    async Task ArmScheduledAppends()
    {
        try
        {
            var scheduledAppends = ScheduledAppendsKey.Resolve(GrainFactory, _eventSequenceKey.EventStore, _eventSequenceKey.Namespace);
            foreach (var delay in _scheduledWakeRetryDelays)
            {
                try
                {
                    await scheduledAppends.Wake();
                    return;
                }
                catch (Exception)
                {
                    await Task.Delay(delay, _timeProvider);
                }
            }

            await scheduledAppends.Wake();
        }
        catch (Exception error)
        {
            LogWithoutThrowing(() => logger.ScheduledAppendsCouldNotBeArmed(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, error));
        }
    }

    /// <summary>
    /// Logs without letting a failing logger escape, for work that follows a durable commit and must not throw.
    /// </summary>
    /// <param name="log">Writes the log message.</param>
    static void LogWithoutThrowing(Action log)
    {
        try
        {
            log();
        }
#pragma warning disable RCS1075 // The events and schedules are durable, so a failing logger must not fault what follows the commit.
        catch (Exception)
        {
            // There is nowhere left to report it.
        }
#pragma warning restore RCS1075
    }

    /// <summary>
    /// Gets what a confirmed append did with its schedules. Storage says so when it acknowledges the commit; when the commit was
    /// confirmed by reading the events back, the schedules are read back too. It never throws, because the append is durable.
    /// </summary>
    /// <param name="schedules">The schedules of the append.</param>
    /// <returns>One result per schedule, in the order they were given.</returns>
    async Task<IReadOnlyList<ScheduleAppendResult>> ResultsOfConfirmed(ScheduledAppendBatch schedules)
    {
        if (schedules.Results is not null) return schedules.ToResults();

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var results = new List<ScheduleAppendResult>();
        foreach (var attempted in schedules.Schedules)
        {
            results.Add(ResultOf(await ReadBackSchedule(attempted, deadline.Token), attempted));
        }

        return results;
    }

    async Task<Storage.ScheduledAppends.ScheduledAppend?> ReadBackSchedule(Storage.ScheduledAppends.ScheduledAppend attempted, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var schedules = storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace).ScheduledAppends;
            return await schedules.Get(attempted.EventSequenceId, attempted.Key).WaitAsync(cancellationToken);
        }
        catch (Exception error)
        {
            // A failed or timed-out read says nothing about the schedule, and the events are confirmed already.
            LogWithoutThrowing(() => logger.ScheduleCouldNotBeReadBack(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, attempted.EventSequenceId, error));
            return null;
        }
    }

    async Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendWithSchedulesToStorage(List<EventToAppendToStorage> events, ScheduledAppendBatch schedules)
    {
        schedules.Results = null;
        schedules.Delivering = [];
        var result = await ((IAppendWithSchedulesStorage)EventSequenceStorage).AppendManyWithSchedules(events, schedules.Schedules);
        if (result.TryGetResult(out var committed))
        {
            schedules.Results = committed.Schedules;
            return Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>.Success(committed.Events);
        }

        var failure = result.GetError();
        if (failure.TryPickT1(out var delivering, out var duplicate))
        {
            schedules.Delivering = delivering.Keys;
            return new DuplicateEventSequenceNumber(EventSequenceNumber.First);
        }

        return duplicate;
    }
}
