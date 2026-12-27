// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The queue reports that it discarded event 2 of the failed partition while a spill's catch-up is preparing and has not chosen
/// where to start, after event 3 was delivered live.
/// </summary>
public class and_a_discard_for_the_failed_partition_is_reported_while_a_catch_up_prepares : given.a_healthy_event_delivered_live_after_the_first_lap
{
    int _startedBeforeSpill;
    ulong _cursorBeforeSpill;

    async Task Because()
    {
        await ConcludeFirstLap();
        _startedBeforeSpill = _started.Count;
        _cursorBeforeSpill = _stateStorage.State.NextEventSequenceNumber;
        var reported = false;
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(async _ =>
        {
            if (!reported)
            {
                reported = true;
                await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("failed", 2UL, 2UL)]);
            }

            return (IImmutableList<JobState>)ImmutableList<JobState>.Empty;
        });
        await _observer.CatchUp();
        await RunStartedCatchUps();
    }

    [Fact] void should_not_have_started_a_catch_up_before_the_spill() => _startedBeforeSpill.ShouldEqual(1);
    [Fact] void should_have_moved_past_it_before_the_spill() => _cursorBeforeSpill.ShouldEqual(4UL);
    [Fact] void should_deliver_it_once() => _delivered.ShouldEqual([3UL]);
}
