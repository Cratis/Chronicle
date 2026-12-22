// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_a_job_ends;

public class and_nothing_needs_another_run : given.a_coordinator
{
    async Task Because()
    {
        _definitions = [Definition("A")];

        // "B" has been removed since the job was asked for it.
        await _coordinator.JobEnded(JobId.New(), RequestFor(Definition("A"), Definition("B")));
    }

    [Fact] void should_not_start_a_job() => _started.ShouldBeEmpty();
    [Fact] void should_have_nothing_pending() => _coordinator.HasPending.ShouldBeFalse();
}
