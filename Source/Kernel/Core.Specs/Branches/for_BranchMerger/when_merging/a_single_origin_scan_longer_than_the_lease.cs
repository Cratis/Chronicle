// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class a_single_origin_scan_longer_than_the_lease : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        TrackOriginLease(_originSequence);
        OriginScanOf([.. Enumerable.Repeat(TimeSpan.FromSeconds(90), 6)]);
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_merge_after_the_scan_outlasts_the_original_lease() => _merged.ShouldEqual(1);
}
