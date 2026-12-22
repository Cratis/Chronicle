// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_a_job_ends;

public class and_a_newer_definition_was_stored : given.a_coordinator
{
    JobState _job;

    async Task Establish()
    {
        _definitions = [Definition("A")];
        _job = Job(JobStatus.Running, RequestFor(Definition("A", "old")));
        await _coordinator.Request(RequestFor(Definition("A")));
    }

    async Task Because()
    {
        // The job reports from its completion hook, while it is still listed as running.
        await _coordinator.JobEnded(_job.Id, (ReindexConstraintsRequest)_job.Request);
        await _coordinator.JobEnded(_job.Id, (ReindexConstraintsRequest)_job.Request);
    }

    [Fact] void should_start_the_deferred_constraint() => StartedNames.First().ShouldEqual("A");
    [Fact] void should_ask_for_the_stored_revision() =>
        _started[0].Changes.Single().Revision.ShouldEqual(ConstraintDefinitionComparison.ComputeRevision(Definition("A")));
}
