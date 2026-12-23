// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_watchdog_runs_while_the_backoff_is_kept : given.an_observer_that_rejoined_the_queue_without_moving
{
    bool _rejoined;
    TimeSpan _backoffAfterwards;

    async Task Establish()
    {
        // The short retries are used up after two more laps, and the backoff is 40 seconds after the four that follow.
        for (var lap = 0; lap < 6; lap++)
        {
            await ConcludeWithoutMovingWhileOffTheQueue();
        }
    }

    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        _rejoined = _queued;
        await ConcludeWithoutMovingWhileOffTheQueue();
        _backoffAfterwards = _observer.CatchUpBackoffUntil - DateTimeOffset.UtcNow;
    }

    [Fact] void should_rejoin_the_physical_queue() => _rejoined.ShouldBeTrue();
    [Fact] async Task should_start_only_the_catch_up_the_watchdog_routed_for() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
    [Fact] async Task should_keep_the_backoff_when_the_entry_is_missing_again() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] void should_continue_the_backoff_from_where_it_was() => (_backoffAfterwards > TimeSpan.FromSeconds(45)).ShouldBeTrue();
    [Fact] void should_not_back_off_for_longer_than_a_watchdog_interval() => (_backoffAfterwards <= TimeSpan.FromSeconds(60)).ShouldBeTrue();
}
