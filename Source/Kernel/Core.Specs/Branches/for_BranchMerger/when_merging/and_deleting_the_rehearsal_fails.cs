// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_deleting_the_rehearsal_fails : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _remover.Remove(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(Task.FromException(new InvalidOperationException("storage unavailable")));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_still_report_the_merge() => _merged.ShouldEqual(1);
    [Fact] void should_have_recorded_the_merge() => _catalog.Received(1).RecordMerge(_scope, 1);
}
