// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_lookup_of_missed_events_fails;

public class and_it_keeps_failing : given.a_healthy_event_appended_before_observing_subscribes
{
    int _subscribedBeforeTicks;
    int _subscribedAfterTicks;
    int _startedWhileFailing;

    void Establish() => _failingLookups = 4;

    async Task Because()
    {
        await ConcludeFirstCatchUp();
        _subscribedBeforeTicks = _subscribed;
        for (var tick = 0; tick < 3; tick++) await _observer.RunWatchdogAsync();
        _subscribedAfterTicks = _subscribed;
        _startedWhileFailing = _started.Count;
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_look_once_per_tick() => _failedLookups.ShouldEqual(4);
    [Fact] void should_not_route_while_it_fails() => _subscribedAfterTicks.ShouldEqual(_subscribedBeforeTicks);
    [Fact] void should_not_catch_up_while_it_fails() => _startedWhileFailing.ShouldEqual(1);
    [Fact] void should_catch_up_once_it_succeeds() => _started.Count.ShouldEqual(2);
}
