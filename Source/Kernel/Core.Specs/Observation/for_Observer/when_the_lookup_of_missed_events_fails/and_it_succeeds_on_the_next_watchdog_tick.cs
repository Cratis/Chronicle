// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_lookup_of_missed_events_fails;

public class and_it_succeeds_on_the_next_watchdog_tick : given.a_healthy_event_appended_before_observing_subscribes
{
    int _startedBeforeTick;
    int _startedAfterTick;

    void Establish() => _failingLookups = 1;

    async Task Because()
    {
        await ConcludeFirstCatchUp();
        _startedBeforeTick = _started.Count;
        await _observer.RunWatchdogAsync();
        _startedAfterTick = _started.Count;
        await RunStartedCatchUps();
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_have_failed_the_lookup() => _failedLookups.ShouldEqual(1);
    [Fact] void should_not_catch_up_before_it_knows() => _startedBeforeTick.ShouldEqual(1);
    [Fact] void should_catch_up_on_the_next_tick() => _startedAfterTick.ShouldEqual(2);
    [Fact] void should_deliver_the_event_once() => _readByCatchUps.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)4UL);
    [Fact] void should_not_catch_up_again() => _started.Count.ShouldEqual(2);
}
