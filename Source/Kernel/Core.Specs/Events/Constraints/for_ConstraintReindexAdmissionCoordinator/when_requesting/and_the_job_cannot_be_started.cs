// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_requesting;

public class and_the_job_cannot_be_started : given.a_coordinator
{
    Result<JobId, string> _result;

    async Task Because()
    {
        _definitions = [Definition("A")];
        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(
                Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)),
                Task.FromResult(Result<JobId, StartJobError>.Success(_startedJob)));
        _result = await _coordinator.Request(RequestFor(Definition("A")));
        await _coordinator.Poll();
    }

    [Fact] void should_report_that_it_failed() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_say_that_it_is_tried_again() => _result.AsT1.ShouldContain("tried again");
    [Fact] void should_try_again() => StartedNames.ShouldContainOnly("A", "A");
    [Fact] void should_have_nothing_left_to_start() => _coordinator.HasPending.ShouldBeFalse();
}
