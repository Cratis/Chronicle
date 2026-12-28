// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_prevalidation_renewal_refuses_the_token : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _originSequence.FenceForMerge(_fence.Token, Arg.Any<IReadOnlyCollection<EventSourceId>>()).Returns(Array.Empty<EventSourceId>(), new EventSourceId[] { "order-1" });
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_report_the_unproven_origin_lease() => _error.ShouldBeOfExactType<BranchMergeOriginLeaseUnproven>();
    [Fact] Task should_not_start_append_renewals() => RenewalOn(_originSequence.DidNotReceive());
    [Fact] void should_write_no_events() => _appended.ShouldBeEmpty();
    [Fact] Task should_release_the_origin_fence() => _originSequence.Received(1).ReleaseMergeFence(_fence.Token);
}
