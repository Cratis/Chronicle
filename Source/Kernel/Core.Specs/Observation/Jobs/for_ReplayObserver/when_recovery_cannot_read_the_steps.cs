// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_recovery_cannot_read_the_steps : given.a_recovering_replay_with_a_step_plan
{
    readonly TimeoutException _storageFailure = new();
    Exception _error;

    void Establish() => _jobStepStorage.GetForJob(_jobId).Returns(Task.FromResult<Catch<IImmutableList<JobStepState>>>(_storageFailure));

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(_job.ResumeForTesting);

    [Fact] void should_surface_the_read_failure() => _error.ShouldEqual(_storageFailure);
    [Fact] void should_not_record_a_status_change() => _stateStorage.State.StatusChanges.ShouldBeEmpty();
    [Fact] void should_not_resume_the_replay() => _replayServiceClient.ReceivedCalls().ShouldBeEmpty();
}
