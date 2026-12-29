// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_lookup_of_missed_events_fails;

public class and_catch_up_backs_off_before_it_is_repeated : given.a_healthy_event_appended_before_observing_subscribes
{
    int _startedDuringBackoff;

    void Establish() => _failingLookups = 1;

    async Task Because()
    {
        await ConcludeFirstCatchUp();
        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddMinutes(1);
        await _observer.RunWatchdogAsync();
        _startedDuringBackoff = _started.Count;
        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddSeconds(-1);
        await _observer.RunWatchdogAsync();
        await RunStartedCatchUps();
    }

    [Fact] void should_have_failed_the_lookup() => _failedLookups.ShouldEqual(1);
    [Fact] void should_not_catch_up_during_the_backoff() => _startedDuringBackoff.ShouldEqual(1);
    [Fact] void should_deliver_the_event_once_after_the_backoff() => _readByCatchUps.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)4UL);
}
