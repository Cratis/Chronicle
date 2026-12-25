// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_steps_of_the_superseded_job_can_not_be_read : given.a_superseded_catch_up_that_is_still_live
{
    void Establish() => _jobStepStorage.GetForJob(_catchUpJob, Arg.Any<JobStepStatus[]>())
        .Returns(Catch<IImmutableList<JobStepState>>.Failed(new IOException("The job step storage is unavailable")));

    async Task Because()
    {
        await SupersedeTheCatchUp(JobStatus.Running);
        await Settle();
    }

    [Fact] void should_not_start_a_catch_up() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
    [Fact] void should_keep_the_hold() => IsHeld.ShouldBeTrue();
}
