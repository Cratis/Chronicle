// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

/// <summary>
/// A merge that failed part way left some of the rehearsal's events in the origin; merging again must not see them as conflicts.
/// </summary>
public class and_the_origin_only_has_events_merged_from_the_rehearsal : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _originEvents.Add(EventFor("order-1", 4));
        _originEvents.Add(EventFor("order-1", 5, BranchProvenance.ForMerge(_scope, EventSequenceId.Log, 0UL, _now)));
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-1", 1, Watermark(4)));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_merge() => _merged.ShouldEqual(2);
    [Fact] void should_expect_the_origin_including_what_was_merged_already() => _appendedScopes[0].Scopes[(EventSourceId)"order-1"].SequenceNumber.ShouldEqual(new EventSequenceNumber(5));
}
