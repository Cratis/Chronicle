// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_admitting;

/// <summary>
/// The caller has to know which constraints have a stored job, or it would rebuild those again together with the refused one.
/// </summary>
public class and_one_constraint_is_held_by_a_stopped_job : given.a_coordinator
{
    Result<ConstraintReindexAdmitted, string> _result;

    void Establish() => Job(JobStatus.Stopped, RequestFor(Definition("A")));

    async Task Because() => _result = await _coordinator.Admit(RequestFor(Definition("A"), Definition("B")));

    [Fact] void should_start_the_other_constraint() => StartedNames.ShouldContainOnly("B");
    [Fact] void should_return_the_started_job() => _result.AsT0.JobId.ShouldEqual(_startedJob);
    [Fact] void should_report_only_the_held_constraint_as_waiting() => _result.AsT0.Waiting.Select(_ => _.Name.Value).ShouldContainOnly("A");
    [Fact] void should_report_a_job_only_for_the_started_constraint() => _result.AsT0.Jobs.ShouldContainOnly(new ConstraintReindexJob("B", _startedJob));
    [Fact] void should_report_the_refusal() => _result.AsT0.Refusal.ShouldNotBeNull();
}
