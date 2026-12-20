// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_rehearsal_after_the_merge_fence_is_released : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    BranchDescriptor _writable;

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        var fence = await _catalog.BeginMerge(_scope);
        var merged = await _catalog.RecordMerge(_scope, 2, fence.Token);

        // The merge's storage removal succeeded, which clears the pending removal.
        await _storage.ClearStorageRemovalPending(merged.Name, merged.Id, merged.LastChanged);
        await _catalog.ReleaseMerge(_scope, fence.Token);
    }

    async Task Because() => _writable = await _catalog.EnsureWritable(_scope, EventSequenceId.Log);

    [Fact] void should_allow_writes_again() => _writable.Status.ShouldEqual(BranchStatus.Active);
}
