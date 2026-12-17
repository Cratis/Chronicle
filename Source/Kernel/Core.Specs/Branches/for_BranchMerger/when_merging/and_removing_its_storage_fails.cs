// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_removing_its_storage_fails : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _remover.Remove(EventStore, _scope).Returns(Task.FromException(new BranchStorageRemovalFailed(_scope.ScopedNamespace.Value, [new InvalidOperationException()])));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_return_the_merged_count() => _merged.ShouldEqual(1);

    [Fact] void should_record_the_merge_then_release_the_fence_even_when_removal_fails() => Received.InOrder(() =>
    {
        _ = _catalog.RecordMerge(_scope, 1, _fence.Token);
        _ = _remover.Remove(EventStore, _scope);
        _ = _catalog.ReleaseMerge(_scope, _fence.Token);
    });
}
