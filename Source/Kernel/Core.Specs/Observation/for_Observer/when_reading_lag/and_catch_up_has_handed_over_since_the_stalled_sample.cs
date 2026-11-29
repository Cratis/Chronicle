// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_reading_lag;

public class and_catch_up_has_handed_over_since_the_stalled_sample : given.an_observer_publishing_a_stalled_sample
{
    ObserverLagSample _afterHandover;

    async Task Because()
    {
        await _observer.CaughtUp(JobId.New(), 20UL, 21UL);
        _afterHandover = (await _observer.GetInformation()).LagSample;
    }

    [Fact] void should_advance_the_cursor_past_the_tail() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(22UL);
    [Fact] void should_not_publish_the_old_sample() => Published.ShouldBeNull();
    [Fact] void should_report_no_sample_until_the_next_watchdog_tick() => _afterHandover.ShouldEqual(ObserverLagSample.NotSampled);
}
