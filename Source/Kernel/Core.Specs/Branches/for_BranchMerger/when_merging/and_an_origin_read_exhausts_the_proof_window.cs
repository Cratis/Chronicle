// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_an_origin_read_exhausts_the_proof_window : given.a_branch_merger
{
    IEventSequence _secondOrigin;
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        (_secondOrigin, _) = AddSecondOriginSequence("order-2");
        TrackOriginLease(_originSequence);
        TrackOriginLease(_secondOrigin);
        OriginScanOf(TimeSpan.FromMinutes(4));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_refuse_to_merge_when_lease_continuity_is_unproven() => _error.ShouldBeOfExactType<BranchMergeOriginLeaseUnproven>();
    [Fact] Task should_not_retake_the_origin_fence() => _originSequence.Received(2).FenceForMerge(_fence.Token, Arg.Any<IReadOnlyCollection<EventSourceId>>());
    [Fact] Task should_not_renew_by_appending() => RenewalOn(_originSequence.DidNotReceive());
    [Fact] void should_write_no_events() => _appended.ShouldBeEmpty();
    [Fact] Task should_release_the_first_origin_fence() => _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
    [Fact] Task should_release_the_second_origin_fence() => _secondOrigin.Received(1).ReleaseMergeFence(_fence.Token);
}
