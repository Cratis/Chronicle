// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_last_replays_failed : given.a_replaying_observer_whose_replays_failed
{
    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_not_replay_before_the_pause_is_over() => await ShouldHaveStartedReplays(0);
    [Fact] void should_report_it_once() => Errors.Count(_ => _.Contains(Refusal)).ShouldEqual(1);
    [Fact] void should_tell_that_no_live_events_are_handled() => Errors.Count(_ => _.Contains("handles no live events")).ShouldEqual(1);
    [Fact] void should_tell_when_the_next_replay_starts() => Errors.Count(_ => _.Contains(_nextReplay.ToString("u", CultureInfo.InvariantCulture))).ShouldEqual(1);
}
