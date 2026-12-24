// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_requesting;

public class and_the_jobs_cannot_be_read : given.a_coordinator
{
    Result<JobId, string> _result;
    int _startedWhileUnknown;

    async Task Because()
    {
        _definitions = [Definition("A")];
        _jobsCannotBeRead = true;
        _result = await _coordinator.Request(RequestFor(Definition("A")));
        await _coordinator.Poll();
        _startedWhileUnknown = _started.Count;

        _jobsCannotBeRead = false;
        await _coordinator.Poll();
    }

    [Fact] void should_refuse_the_request() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_start_a_job_while_the_jobs_are_unknown() => _startedWhileUnknown.ShouldEqual(0);
    [Fact] void should_start_it_once_the_jobs_can_be_read() => StartedNames.ShouldContainOnly("A");
}
