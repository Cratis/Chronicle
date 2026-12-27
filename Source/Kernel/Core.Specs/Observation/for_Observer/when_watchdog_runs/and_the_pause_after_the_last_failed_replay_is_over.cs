// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_pause_after_the_last_failed_replay_is_over : given.a_replaying_observer_whose_replays_failed
{
    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        _now = _nextReplay;
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_replay_once() => await ShouldHaveStartedReplays(1);
}
