// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class selected_events : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-2", 1, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-3", 2, Watermark(4)));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, [new EventSequenceNumber(0), new EventSequenceNumber(2)]);

    [Fact] void should_merge_only_the_selected_events() => _appended.SelectMany(_ => _).Select(_ => _.EventSourceId.Value).ShouldContainOnly("order-1", "order-3");
    [Fact] void should_report_how_many_were_merged() => _merged.ShouldEqual(2);
}
