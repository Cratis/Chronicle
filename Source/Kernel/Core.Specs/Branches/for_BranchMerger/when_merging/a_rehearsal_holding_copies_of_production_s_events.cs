// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class a_rehearsal_holding_copies_of_production_s_events : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _originEvents.Add(EventFor("order-1", 4));
        _rehearsalEvents.Add(EventFor("order-2", 0, Watermark(3)));
        _rehearsalEvents.Add(EventFor("order-1", 1, BranchProvenance.ForMirror(4UL, _now)));
        _rehearsalEvents.Add(EventFor("order-2", 2, Watermark(4)));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_merge_only_the_rehearsal_s_own_events() => _merged.ShouldEqual(2);
    [Fact] void should_not_append_production_s_events_to_production_again() => _appended.SelectMany(_ => _).Select(_ => _.EventSourceId.Value).ShouldContainOnly("order-2", "order-2");
}
