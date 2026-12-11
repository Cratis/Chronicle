// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_SnapshotBranches;

public class when_asking_for_a_rehearsal : given.snapshot_branches
{
    static readonly BranchForkPoint _ofStaging = new(BranchScope.ForBranch("tenant-a", "Staging", "what-if"), 3UL, false);
    IReadOnlyList<BranchForkPoint> _forkedBefore;

    void Establish() => _catalog.GetForkPoints(Arg.Is<BranchOrigin>(origin => origin.Value == "staging")).Returns([_ofStaging]);

    async Task Because() => _forkedBefore = await _snapshots.ForkedBefore("shop", BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace, 4UL);

    [Fact] void should_ask_the_catalog_of_the_namespace_for_the_rehearsal_s_branches() => _forkedBefore.ShouldContainOnly([_ofStaging]);
}
