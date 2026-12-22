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
            LogScheduledAppendsCouldNotBeArmed(error);
        }
    }

    void LogScheduledAppendsCouldNotBeArmed(Exception error)
    {
        try
        {
            logger.ScheduledAppendsCouldNotBeArmed(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, error);
        }
#pragma warning disable RCS1075 // Nothing awaits the arming, so a failing logger must not fault it.
        catch (Exception)
        {
            // The schedules are durable and recovery re-arms them.
        }
#pragma warning restore RCS1075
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
