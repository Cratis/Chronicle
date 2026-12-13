// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_live_delivery_admission;

public class when_one_event_reaches_all_three : given.three_blocked_observers
{
    int _startedBeforeRelease;

    async Task Because()
    {
        await _queue.Enqueue([_event]);
        StartWorkers();
        _startedBeforeRelease = _delivered.Reader.Count;
    }

    [Fact] void should_never_deliver_to_more_than_two_at_once() => _peakDeliveries.ShouldBeLessThanOrEqual(2);
    [Fact] void should_deliver_live_to_as_many_as_there_are_places() => _startedBeforeRelease.ShouldEqual(2);
    [Fact] void should_move_the_one_without_a_place_to_catch_up() => _observers.Sum(observer => observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.CatchUp))).ShouldEqual(1);
    [Fact] void should_tell_the_spilled_observer_which_live_deliveries_were_discarded() => _observers.Sum(observer => observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.LiveDeliveriesDiscarded))).ShouldEqual(1);
}
