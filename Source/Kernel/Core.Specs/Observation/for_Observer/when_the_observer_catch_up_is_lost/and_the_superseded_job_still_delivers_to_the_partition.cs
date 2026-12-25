// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_superseded_job_still_delivers_to_the_partition : given.a_superseded_catch_up_that_is_still_live
{
    bool _heldWhileItRuns;
    int _startedWhileItRuns;

    void Establish() => HasUnfinishedSteps(new HandleEventsForPartitionState { Partition = _waitingPartition });

    async Task Because()
    {
        await SupersedeTheCatchUp(JobStatus.Running);
        await Settle();
        _heldWhileItRuns = IsHeld;
        _startedWhileItRuns = PartitionsCaughtUpFromTheWaitingEvent.Count();

        Lists();
        HasUnfinishedSteps();
        await _observer.RunWatchdogAsync();
        await Settle();
    }

    [Fact] void should_not_start_a_catch_up_next_to_it() => _startedWhileItRuns.ShouldEqual(0);
    [Fact] void should_keep_the_hold_while_it_runs() => _heldWhileItRuns.ShouldBeTrue();
    [Fact] void should_catch_up_from_the_waiting_event_when_it_is_gone() => PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
}
