// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using LookupResult = Cratis.Monads.Result<Cratis.Chronicle.Concepts.Events.EventSequenceNumber, Cratis.Chronicle.EventSequences.GetSequenceNumberError>;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_observer_is_unsubscribed_while_the_waiting_event_is_looked_up : given.an_observer_settling_after_zero_work
{
    readonly TaskCompletionSource<LookupResult> _lookup = new();
    bool _settling;
    int _lookupsOnceUnsubscribed;

    void Establish()
    {
        _queued = false;

        // Settling looks for the waiting event right after finding the queue entry missing; earlier lookups are answered.
        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(_ =>
        {
            _settling = true;
            return _queued;
        });
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => _settling ? _lookup.Task : Task.FromResult<LookupResult>((EventSequenceNumber)1UL));
    }

    async Task Because()
    {
        var settling = _observer.CaughtUp(_jobId, 0UL);
        settling.IsCompleted.ShouldBeFalse();
        _settling.ShouldBeTrue();
        await _observer.Unsubscribe();
        _lookupsOnceUnsubscribed = LookupCount();
        _lookup.SetResult((EventSequenceNumber)1UL);
        await settling;
    }

    [Fact] async Task should_stay_disconnected() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
    [Fact] void should_not_route_again() => LookupCount().ShouldEqual(_lookupsOnceUnsubscribed);
    [Fact] void should_not_rejoin_the_physical_queue() => _queued.ShouldBeFalse();
    [Fact] async Task should_not_start_another_catch_up() =>
        await _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());

    int LookupCount() => _eventSequence.ReceivedCalls().Count(_ =>
        string.Equals(_.GetMethodInfo().Name, nameof(IEventSequence.GetNextSequenceNumberGreaterOrEqualTo), StringComparison.Ordinal) ||
        string.Equals(_.GetMethodInfo().Name, nameof(IEventSequence.GetTailSequenceNumber), StringComparison.Ordinal));
}
