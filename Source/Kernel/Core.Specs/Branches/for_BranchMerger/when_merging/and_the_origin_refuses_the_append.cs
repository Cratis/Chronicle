// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_the_origin_refuses_the_append : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _originSequence.Configure().AppendManyWithIdempotencyKeys(default!, default!, default!, default!, default!, default!)
            .ReturnsForAnyArgs(new IdempotentAppendManyResult(AppendManyResult.Failed(CorrelationId.New(), [AppendError.AppendOutcomeUnknown])));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_report_the_append_failure() => _error.ShouldBeOfExactType<BranchMergeAppendFailed>();
    [Fact] void should_release_the_write_fence() => _catalog.Received(1).ReleaseMerge(_scope, _fence.Token);
}
