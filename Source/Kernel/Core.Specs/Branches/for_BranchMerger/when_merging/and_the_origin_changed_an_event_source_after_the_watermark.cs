// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_the_origin_changed_an_event_source_after_the_watermark : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _originEvents.Add(EventFor("order-1", 4));
        _originEvents.Add(EventFor("order-1", 7));
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-2", 1, Watermark(4)));
        _catalog.ReleaseMerge(_scope, _fence.Token).Returns(Task.FromException(new TimeoutException()));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_report_the_conflict_even_when_releasing_the_fence_fails() => _error.ShouldBeOfExactType<BranchMergeConflicts>();
    [Fact] void should_name_the_conflicting_event_source() => ((BranchMergeConflicts)_error).Conflicts.ShouldContainOnly(new BranchMergeConflict(EventSequenceId.Log, "order-1"));
    [Fact] void should_merge_nothing() => _originSequence.DidNotReceiveWithAnyArgs().AppendMergeBatch(default, default!, default!, default!, default!, default!, default!);
    [Fact] Task should_release_the_origin_fence() => _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
    [Fact] void should_keep_the_rehearsal() => _catalog.DidNotReceiveWithAnyArgs().RecordMerge(default!, default, default);
    [Fact] void should_try_to_release_the_write_fence() => _catalog.Received(1).ReleaseMerge(_scope, _fence.Token);
}
