// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_gap_has_holes_across_partitions : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish() => _log.AddRange([
        EventAt(11, "first"),
        EventAt(12, "second", tag: "not-matched"),
        EventAt(13, "second"),
        EventAt(14, "first")]);

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_skip_filtered_events_and_deliver_consecutive_runs_in_order() => _delivered.ShouldEqual([_log[0], _log[2], _log[3]]);
}
