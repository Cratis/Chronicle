// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class when_the_catalog_lease_would_run_out : given.a_branch_merger
{
    IEventCursor _cursor;
    IEventSequence _secondOrigin;
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        (_secondOrigin, _) = AddSecondOriginSequence("order-2");
        _cursor = OriginScanOf(BranchCatalog.MergeFenceLifetime - TimeSpan.FromMinutes(4));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_report_the_lost_catalog_fence() => _error.ShouldBeOfExactType<BranchMergeFenceLost>();
    [Fact] Task should_not_start_another_page() => _cursor.Received(1).MoveNext();
    [Fact] void should_write_no_events() => _appended.ShouldBeEmpty();
    [Fact] Task should_not_record_the_merge() => _catalog.DidNotReceiveWithAnyArgs().RecordMerge(default!, default, default);
    [Fact] Task should_release_the_first_origin_fence() => _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
    [Fact] Task should_release_the_second_origin_fence() => _secondOrigin.Received(1).ReleaseMergeFence(_fence.Token);
    [Fact] Task should_release_the_catalog_fence() => _catalog.Received(1).ReleaseMerge(_scope, _fence.Token);
}
