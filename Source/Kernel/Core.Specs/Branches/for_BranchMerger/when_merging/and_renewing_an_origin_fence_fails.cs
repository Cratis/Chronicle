// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_renewing_an_origin_fence_fails : given.a_branch_merger
{
    void Establish() => _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_stop_before_writing_and_release_all_fences(bool throws)
    {
        var (secondOrigin, _) = AddSecondOriginSequence("order-2");
        var failure = new IdempotentAppendManyResult(AppendManyResult.Failed(CorrelationId.New(), [AppendError.ConstraintIndexUnavailable]));
        RenewalOn(secondOrigin.Configure()).Returns(throws
            ? Task.FromException<IdempotentAppendManyResult>(new TimeoutException())
            : Task.FromResult(failure));

        (await Catch.Exception(() => _merger.Merge(EventStore, _scope, []))).ShouldBeOfExactType<BranchMergeOriginFenceLost>();

        _appended.ShouldBeEmpty();
        await _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
        await secondOrigin.Received(1).ReleaseMergeFence(_fence.Token);
        await _catalog.Received(1).ReleaseMerge(_scope, _fence.Token);
    }
}
