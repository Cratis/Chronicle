// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_a_batch_outcome_is_unknown : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _originSequence.Configure().AppendMergeBatch(default, default!, default!, default!, default!, default!, default!)
            .ReturnsForAnyArgs(
                new IdempotentAppendManyResult(AppendManyResult.Failed(CorrelationId.New(), [AppendError.AppendOutcomeUnknown])),
                new IdempotentAppendManyResult(AppendManyResult.Success(CorrelationId.New(), [5UL])));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_merge_the_event_on_retry() => _merged.ShouldEqual(1);
}
