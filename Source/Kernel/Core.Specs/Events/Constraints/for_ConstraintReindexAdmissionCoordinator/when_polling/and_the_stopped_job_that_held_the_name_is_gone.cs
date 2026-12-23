// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_polling;

public class and_the_stopped_job_that_held_the_name_is_gone : given.a_coordinator
{
    int _startedWhileHeld;

    async Task Establish()
    {
        _definitions = [Definition("A", "changed")];
        Job(JobStatus.Stopped, RequestFor(Definition("A")));
        await _coordinator.Request(RequestFor(Definition("A", "changed")));
        await _coordinator.Poll();
        _startedWhileHeld = _started.Count;
        _jobs.Clear();
    }

    async Task Because() => await _coordinator.Poll();

    [Fact] void should_not_start_beside_the_stopped_job() => _startedWhileHeld.ShouldEqual(0);
    [Fact] void should_start_the_refused_reindex() => StartedNames.ShouldContainOnly("A");
}
