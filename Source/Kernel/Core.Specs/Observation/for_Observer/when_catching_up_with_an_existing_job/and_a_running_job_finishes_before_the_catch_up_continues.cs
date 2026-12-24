// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_with_an_existing_job;

public class and_a_running_job_finishes_before_the_catch_up_continues : given.an_existing_catch_up_job_that_finishes_early
{
    readonly TaskCompletionSource<Catch<IImmutableList<JobStepState>>> _steps = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override JobStatus ExistingStatus => JobStatus.Running;

    void Establish() => _jobStepStorage.GetForJob(_existingJob, Arg.Any<JobStepStatus[]>()).Returns(_ => Reached(_steps.Task));

    Task Because() => FinishTheJobBeforeTheCatchUpContinues(() =>
        _steps.SetResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty)));

    [Fact] void should_not_leave_an_observer_wide_claim() => _claimLeft.ShouldBeNull();
    [Fact] void should_let_the_next_catch_up_register_its_partitions() => _nextRegistered.ShouldBeTrue();
}
