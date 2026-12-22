// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_polling;

public class and_a_job_from_before_activation_is_gone : given.a_coordinator
{
    async Task Establish()
    {
        _definitions = [Definition("A"), Definition("C")];
        Job(JobStatus.Running, RequestFor(Definition("A", "old")));
        await _coordinator.Request(RequestFor(Definition("C")));
        _jobs.Clear();
    }

    async Task Because() => await _coordinator.Poll();

    [Fact] void should_rebuild_from_the_stored_definition() => StartedNames.ShouldContain("A");
}
