// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_new_sequences_keep_appearing : given.a_branch_merger
{
    Exception _error;
    int _listings;

    void Establish()
    {
        _source.GetEventSequences().Returns(_ => new EventSequenceId[] { EventSequenceId.Log, new($"sequence-{++_listings}") });
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_refuse_to_merge_an_unstable_source() => _error.ShouldBeOfExactType<BranchMergeDrainDidNotStabilize>();
    [Fact] void should_release_the_write_fence() => _catalog.Received(1).ReleaseMerge(_scope, _fence.Token);
    [Fact] void should_not_read_the_events() => _sourceLog.DidNotReceive().GetFromSequenceNumber(Arg.Any<EventSequenceNumber>());
    [Fact] void should_append_nothing() => _appended.ShouldBeEmpty();
}
