// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.when_requesting;

public class and_no_jobs_are_outstanding : given.a_coordinator
{
    async Task Because() => await _coordinator.Request(RequestFor(Definition("first")));

    [Fact] void should_start_the_reindex() => StartedNames.ShouldContainOnly("first");
    [Fact] void should_not_read_the_definitions() => _definitionReads.ShouldEqual(0);
}
