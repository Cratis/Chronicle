// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;
using LookupResult = Cratis.Monads.Result<Cratis.Chronicle.Concepts.Events.EventSequenceNumber, Cratis.Chronicle.EventSequences.GetSequenceNumberError>;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_a_stale_job_reports_while_the_waiting_event_is_looked_up : given.an_observer_that_rejoined_the_queue_without_moving
{
    readonly TaskCompletionSource<LookupResult> _lookup = new();
    bool _hold;
    bool _settling;

    async Task Establish()
    {
        // Settling looks for the waiting event right after finding the queue entry missing; earlier lookups are answered.
        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(_ =>
        {
            _settling = _hold;
            return _queued;
        });
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => _settling ? _lookup.Task : Task.FromResult<LookupResult>((EventSequenceNumber)1UL));
        for (var lap = 0; lap < 8; lap++)
        {
            await ConcludeWithoutMovingWhileOffTheQueue();
        }
    }

    async Task Because()
    {
        _hold = true;
        var settling = ConcludeWithoutMovingWhileOffTheQueue();
        settling.IsCompleted.ShouldBeFalse();
        var epoch = await _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 1UL);
        _observer.AttachObserverWideJob(epoch!.Value, JobId.New());
        await _observer.CaughtUp(JobId.New(), 0UL);
        _lookup.SetResult((EventSequenceNumber)1UL);
        await settling;
    }

    [Fact] async Task should_keep_the_backoff() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] void should_not_back_off_for_longer_than_a_watchdog_interval() =>
        (_observer.CatchUpBackoffUntil - DateTimeOffset.UtcNow <= TimeSpan.FromSeconds(60)).ShouldBeTrue();
}
