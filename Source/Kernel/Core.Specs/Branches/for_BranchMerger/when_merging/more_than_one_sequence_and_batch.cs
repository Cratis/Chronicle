// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class more_than_one_sequence_and_batch : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        for (var ordinal = 0UL; ordinal <= 2 * BranchMerger.BatchSize; ordinal++)
        {
            _rehearsalEvents.Add(EventFor("order-1", ordinal, Watermark(4)));
        }
        var (secondOrigin, _) = AddSecondOriginSequence("order-2");
        TrackOriginLease(_originSequence, () => _clock.Advance(TimeSpan.FromMinutes(2)));
        TrackOriginLease(secondOrigin);
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_still_merge_the_second_sequence_after_the_first_outlasts_its_original_lease() =>
        _merged.ShouldEqual(_rehearsalEvents.Count + 1);
}
