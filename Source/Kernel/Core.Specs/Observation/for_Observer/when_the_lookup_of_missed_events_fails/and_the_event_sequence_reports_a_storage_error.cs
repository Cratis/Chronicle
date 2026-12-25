// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_lookup_of_missed_events_fails;

/// <summary>
/// The event sequence turns a storage failure into an error result, so nothing is thrown. No later event is appended.
/// </summary>
public class and_the_event_sequence_reports_a_storage_error : given.a_healthy_event_appended_before_observing_subscribes
{
    int _reportedBeforeTick;
    int _startedBeforeTick;
    int _startedAfterTick;

    void Establish() => _storageErrors = 1;

    async Task Because()
    {
        await ConcludeFirstCatchUp();
        _reportedBeforeTick = _reportedStorageErrors;
        _startedBeforeTick = _started.Count;
        await _observer.RunWatchdogAsync();
        _startedAfterTick = _started.Count;
        await RunStartedCatchUps();
    }

    [Fact] void should_have_reported_the_error_on_entering_observing() => _reportedBeforeTick.ShouldEqual(1);
    [Fact] void should_not_catch_up_before_it_knows() => _startedBeforeTick.ShouldEqual(1);
    [Fact] void should_catch_up_on_the_next_tick() => _startedAfterTick.ShouldEqual(2);
    [Fact] void should_deliver_the_event_once() => _readByCatchUps.ShouldEqual([3UL]);
}
