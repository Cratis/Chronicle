// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_starting;

public class a_branch_from_a_registered_rehearsal : given.a_branch_catalog
{
    BranchDescriptor _branch;

    async Task Establish() => await _catalog.RegisterRehearsal("Staging", false);

    async Task Because() => _branch = await StartSimulation("Staging");

    [Fact] void should_record_how_far_it_sees_main_through_the_rehearsal() => _branch.MainForkPoint.ShouldEqual(_tail);
    [Fact] void should_have_the_rehearsal_as_origin() => _branch.Origin.Rehearsal!.IsSameAs("Staging").ShouldBeTrue();
}
