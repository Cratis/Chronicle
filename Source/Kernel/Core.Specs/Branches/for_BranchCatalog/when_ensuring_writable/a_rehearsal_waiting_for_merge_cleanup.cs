// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_rehearsal_waiting_for_merge_cleanup : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    Exception _error;

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        var fence = await _catalog.BeginMerge(_scope);
        _clock.Advance(BranchCatalog.MergeFenceLifetime / 2);
        await _catalog.RecordMerge(_scope, 2, fence.Token);
        _clock.Advance((BranchCatalog.MergeFenceLifetime / 2) + TimeSpan.FromTicks(1));
        _appended.Clear();
    }

    async Task Because() => _error = await Catch.Exception(() => _catalog.EnsureWritable(_scope, EventSequenceId.Log));

    [Fact] void should_refuse_writes_after_the_original_fence_deadline() => _error.ShouldBeOfExactType<BranchIsMerging>();
    [Fact] void should_not_register_the_rehearsal_again() => _appended.ShouldBeEmpty();
}
