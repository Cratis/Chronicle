// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The jobs can be read when the other catch-up concludes, so the hold is looked at there, before the observer routes.
/// </summary>
public class and_another_observer_catch_up_concludes_while_the_superseded_job_delivers_to_the_partition : given.a_superseded_catch_up_that_is_still_live
{
    void Establish() => HasUnfinishedSteps(new HandleEventsForPartitionState { Partition = _waitingPartition });

    Task Because() => SupersedeTheCatchUp(JobStatus.Running, jobsCanBeReadAtTheConclusion: true);

    [Fact] void should_not_start_a_catch_up_next_to_it() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
    [Fact] void should_keep_the_hold() => IsHeld.ShouldBeTrue();
}
