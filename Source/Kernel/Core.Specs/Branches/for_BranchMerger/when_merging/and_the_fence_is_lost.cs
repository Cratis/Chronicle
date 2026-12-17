// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_the_fence_is_lost : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _catalog.RecordMerge(_scope, 1, _fence.Token).Returns(Task.FromException<BranchDescriptor>(new BranchMergeFenceLost(_scope)));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_report_the_lost_fence() => _error.ShouldBeOfExactType<BranchMergeFenceLost>();
    [Fact] void should_keep_the_source_storage() => _remover.DidNotReceive().Remove(EventStore, _scope);
}
