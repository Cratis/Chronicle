// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_admitting;

/// <summary>
/// The caller has to tell a job that rebuilds the requested definition from one that only stands in its way.
/// </summary>
public class and_the_constraints_are_split_over_several_jobs : given.a_coordinator
{
    Result<ConstraintReindexAdmitted, string> _result;
    JobState _preparing;

    void Establish()
    {
        _preparing = Job(JobStatus.PreparingJob, RequestFor(Definition("A")));
        Job(JobStatus.Running, RequestFor(Definition("B", "old")));
    }

    async Task Because() => _result = await _coordinator.Admit(RequestFor(Definition("A"), Definition("B"), Definition("C")));

    [Fact] void should_report_the_job_of_every_reused_and_started_constraint() => _result.AsT0.Jobs.ShouldContainOnly(new ConstraintReindexJob("A", _preparing.Id), new ConstraintReindexJob("C", _startedJob));
    [Fact] void should_report_the_preparing_and_the_held_constraint_as_waiting() => _result.AsT0.Waiting.Select(_ => _.Name.Value).ShouldContainOnly("A", "B");
}
