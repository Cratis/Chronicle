// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_branch_with_an_expired_merge_fence : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    BranchDescriptor _writable;

    async Task Establish()
    {
        await StartSimulation();
        await _catalog.BeginMerge(_scope);
        _clock.Advance(BranchCatalog.MergeFenceLifetime);
    }

    async Task Because() => _writable = await _catalog.EnsureWritable(_scope, EventSequenceId.Log);

    [Fact] void should_allow_writes_again() => _writable.Status.ShouldEqual(BranchStatus.Active);
}
