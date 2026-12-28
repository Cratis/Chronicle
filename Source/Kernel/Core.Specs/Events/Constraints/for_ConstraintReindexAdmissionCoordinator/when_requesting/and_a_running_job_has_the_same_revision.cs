// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_requesting;

public class and_a_running_job_has_the_same_revision : given.a_coordinator
{
    Result<JobId, string> _result;
    JobState _job;

    void Establish() => _job = Job(JobStatus.Running, RequestFor(Definition("A")));

    async Task Because() => _result = await _coordinator.Request(RequestFor(Definition("A")));

    [Fact] void should_not_start_a_job() => _started.ShouldBeEmpty();
    [Fact] void should_return_the_running_job() => _result.AsT0.ShouldEqual(_job.Id);
}
