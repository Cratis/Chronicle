// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_requesting;

public class and_a_running_job_holds_part_of_the_names_with_another_revision : given.a_coordinator
{
    void Establish()
    {
        _definitions = [Definition("A"), Definition("B"), Definition("C")];
        Job(JobStatus.Running, RequestFor(Definition("A", "old"), Definition("B")));
    }

    async Task Because() => await _coordinator.Request(RequestFor(Definition("A"), Definition("C")));

    [Fact] void should_start_only_the_free_constraint() => StartedNames.ShouldContainOnly("C");
    [Fact] void should_have_work_pending() => _coordinator.HasPending.ShouldBeTrue();
}
