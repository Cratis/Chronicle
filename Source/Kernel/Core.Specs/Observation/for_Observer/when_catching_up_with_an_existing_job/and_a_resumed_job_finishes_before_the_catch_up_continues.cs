// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_with_an_existing_job;

public class and_a_resumed_job_finishes_before_the_catch_up_continues : given.an_existing_catch_up_job_that_finishes_early
{
    readonly TaskCompletionSource<bool> _resumed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override JobStatus ExistingStatus => JobStatus.Stopped;

    void Establish() => _jobsManager.Resume(_existingJob).Returns(_ => Reached(_resumed.Task));

    Task Because() => FinishTheJobBeforeTheCatchUpContinues(() => _resumed.SetResult(true));

    [Fact] void should_not_leave_an_observer_wide_claim() => _claimLeft.ShouldBeNull();
    [Fact] void should_let_the_next_catch_up_register_its_partitions() => _nextRegistered.ShouldBeTrue();
}
