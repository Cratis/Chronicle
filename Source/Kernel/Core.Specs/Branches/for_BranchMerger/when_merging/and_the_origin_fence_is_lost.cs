// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_the_origin_fence_is_lost : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _originSequence.Configure().AppendMergeBatch(default, default!, default!, default!, default!, default!, default!)
            .ReturnsForAnyArgs(new IdempotentAppendManyResult(AppendManyResult.Failed(CorrelationId.New(), [AppendError.MergeFenceLost])));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_report_the_lost_origin_fence() => _error.ShouldBeOfExactType<BranchMergeOriginFenceLost>();
    [Fact] Task should_release_the_origin_fence() => _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
}
