// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.when_creating_with_branches_tracked;

public class for_a_namespace_of_the_application : given.branch_sinks
{
    ISinks _sinks;

    void Because() => _sinks = BranchSinks.For("tenant-a", _ => _namespaceSinks, () => _eventStore, Substitute.For<ISnapshotBranches>());

    [Fact] void should_keep_what_branches_of_main_see() => _sinks.ShouldBeOfExactType<SnapshotSinks>();
}
