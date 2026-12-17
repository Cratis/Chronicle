// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_another_merge_holds_an_origin_event_source : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        var (sequence, _) = AddSecondOriginSequence("order-2");
        sequence.FenceForMerge(_fence.Token, Arg.Any<IReadOnlyCollection<EventSourceId>>()).Returns(new EventSourceId[] { "order-2" });
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_refuse_the_merge_as_busy() => _error.ShouldBeOfExactType<BranchMergeOriginBusy>();
    [Fact] void should_merge_nothing() => _appended.ShouldBeEmpty();
    [Fact] Task should_release_the_fence_it_already_took() => _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
}
