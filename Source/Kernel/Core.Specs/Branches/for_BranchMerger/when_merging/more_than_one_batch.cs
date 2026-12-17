// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class more_than_one_batch : given.a_branch_merger
{
    const ulong FirstOriginAppend = 10;

    void Establish()
    {
        for (var index = 0UL; index <= BranchMerger.BatchSize; index++)
        {
            _rehearsalEvents.Add(EventFor("order-1", index, Watermark(4)));
        }
        _rehearsalEvents.Add(EventFor("order-2", BranchMerger.BatchSize + 1, Watermark(9)));

        var nextOriginSequence = FirstOriginAppend;
        _originSequence.Configure().AppendMergeBatch(default, default!, default!, default!, default!, default!, default!)
            .ReturnsForAnyArgs(call => new IdempotentAppendManyResult(AppendManyResult.Success(
                call.ArgAt<CorrelationId>(3),
                call.ArgAt<IEnumerable<EventToAppend>>(1).Select(_ => new EventSequenceNumber(nextOriginSequence++)))));
    }

    Task Because() => _merger.Merge(EventStore, _scope, []);

    [Fact] void should_guard_the_source_from_the_later_batch_before_writing() =>
        _appendedScopes[0].Scopes[(EventSourceId)"order-2"].SequenceNumber.ShouldEqual(new EventSequenceNumber(9));

    [Fact] void should_guard_the_recurring_source_from_the_last_event_appended_for_it() =>
        _appendedScopes[1].Scopes[(EventSourceId)"order-1"].SequenceNumber.ShouldEqual(new EventSequenceNumber(FirstOriginAppend + BranchMerger.BatchSize - 1));

    [Fact] void should_guard_the_new_source_from_its_original_expectation() =>
        _appendedScopes[1].Scopes[(EventSourceId)"order-2"].SequenceNumber.ShouldEqual(new EventSequenceNumber(9));
}
