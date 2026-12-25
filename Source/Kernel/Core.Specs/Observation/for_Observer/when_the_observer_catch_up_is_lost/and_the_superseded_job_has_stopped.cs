// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// A stopped job that lost its claim is refused when it is resumed, so its steps never finish.
/// </summary>
public class and_the_superseded_job_has_stopped : given.a_superseded_catch_up_that_is_still_live
{
    void Establish() => HasUnfinishedSteps(new HandleEventsForPartitionState { Partition = _waitingPartition });

    async Task Because()
    {
        await SupersedeTheCatchUp(JobStatus.Stopped);
        await Settle();
    }

    [Fact] void should_catch_up_from_the_waiting_event() => PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
}
