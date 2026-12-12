// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.when_creating_with_branches_tracked;

public class for_a_rehearsal : given.branch_sinks
{
    ISinks _sinks;

    void Because() => _sinks = BranchSinks.For(BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace, _ => _namespaceSinks, () => _eventStore, Substitute.For<ISnapshotBranches>());

    [Fact] void should_keep_what_branches_of_the_rehearsal_see() => _sinks.ShouldBeOfExactType<SnapshotSinks>();
}
