// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.when_creating_with_branches_tracked;

public class for_a_branch : given.branch_sinks
{
    ISinks _sinks;

    void Because() => _sinks = BranchSinks.For(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "what-if").ScopedNamespace, _ => _namespaceSinks, () => _eventStore, Substitute.For<ISnapshotBranches>());

    [Fact] void should_not_keep_anything_for_branches_since_a_branch_has_none() => _sinks.ShouldBeOfExactType<BranchSinks>();
}
