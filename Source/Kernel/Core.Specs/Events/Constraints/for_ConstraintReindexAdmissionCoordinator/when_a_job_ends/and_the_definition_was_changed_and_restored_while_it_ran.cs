// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_a_job_ends;

public class and_the_definition_was_changed_and_restored_while_it_ran : given.a_coordinator
{
    JobState _job;

    async Task Establish()
    {
        _job = Job(JobStatus.Running, RequestFor(Definition("A")));
        _definitions = [Definition("A", "changed")];
        await _coordinator.Request(RequestFor(Definition("A", "changed")));
        _definitions = [Definition("A")];
        await _coordinator.Request(RequestFor(Definition("A")));
        await _coordinator.Poll();
    }

    async Task Because() => await _coordinator.JobEnded(_job.Id, (ReindexConstraintsRequest)_job.Request);

    [Fact] void should_rebuild_it_because_the_job_may_have_read_the_other_definition() => StartedNames.ShouldContainOnly("A");
    [Fact] void should_ask_for_the_restored_definition() =>
        _started[0].Changes.Single().Revision.ShouldEqual(ConstraintDefinitionComparison.ComputeRevision(Definition("A")));
}
