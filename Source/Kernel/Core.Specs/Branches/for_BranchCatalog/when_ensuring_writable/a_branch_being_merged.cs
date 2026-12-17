// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_branch_being_merged : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    BranchMergeFence _fence;
    Exception _error;

    async Task Establish()
    {
        await StartSimulation();
        await _catalog.EnsureWritable(_scope, EventSequenceId.Log);
        _fence = await _catalog.BeginMerge(_scope);
    }

    async Task Because() => _error = await Catch.Exception(() => _catalog.EnsureWritable(_scope, EventSequenceId.Log));

    [Fact] void should_include_previously_admitted_writers() => _fence.ConfirmedSequences.ShouldContainOnly(EventSequenceId.Log);
    [Fact] void should_refuse_writes() => _error.ShouldBeOfExactType<BranchIsMerging>();
    [Fact] async Task should_also_refuse_writes_from_legacy_callers() =>
        (await Catch.Exception(() => _catalog.EnsureWritable(_scope))).ShouldBeOfExactType<BranchIsMerging>();
}
