// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_requesting;

public class and_a_stopped_job_holds_the_name : given.a_coordinator
{
    Result<JobId, string> _result;

    void Establish() => Job(JobStatus.Stopped, RequestFor(Definition("A")));

    async Task Because() => _result = await _coordinator.Request(RequestFor(Definition("A")));

    [Fact] void should_not_start_a_job() => _started.ShouldBeEmpty();
    [Fact] void should_refuse() => _result.IsSuccess.ShouldBeFalse();
}
