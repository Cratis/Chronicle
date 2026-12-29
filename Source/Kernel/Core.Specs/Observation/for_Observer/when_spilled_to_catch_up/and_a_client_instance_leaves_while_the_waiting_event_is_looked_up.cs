// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using LookupResult = Cratis.Monads.Result<Cratis.Chronicle.Concepts.Events.EventSequenceNumber, Cratis.Chronicle.EventSequences.GetSequenceNumberError>;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_a_client_instance_leaves_while_the_waiting_event_is_looked_up : given.an_observer_that_rejoined_the_queue_without_moving
{
    readonly TaskCompletionSource<LookupResult> _lookup = new();
    readonly ConnectedClient _leaving = new() { ConnectionId = "leaving", Version = "1.0.0" };
    readonly ConnectedClient _staying = new() { ConnectionId = "staying", Version = "1.0.0" };
    bool _hold;
    bool _settling;

    async Task Establish()
    {
        await _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero, _leaving);
        await _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero, _staying);
        (await _observer.GetSubscription()).Targets.Count.ShouldEqual(2);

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

        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        _hold = true;
        var settling = ConcludeWithoutMovingWhileOffTheQueue();
        settling.IsCompleted.ShouldBeFalse();
        await _observer.UnsubscribeIfMatchesClient(_leaving.ConnectionId);
        _lookup.SetResult((EventSequenceNumber)1UL);
        await settling;
    }

    [Fact] async Task should_keep_the_backoff() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] void should_not_back_off_for_longer_than_a_watchdog_interval() =>
        (_observer.CatchUpBackoffUntil - DateTimeOffset.UtcNow <= TimeSpan.FromSeconds(60)).ShouldBeTrue();
    [Fact] async Task should_not_start_another_catch_up() =>
        await _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
