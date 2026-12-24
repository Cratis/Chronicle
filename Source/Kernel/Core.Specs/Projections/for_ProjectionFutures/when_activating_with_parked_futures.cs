// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_activating_with_parked_futures : given.a_parking_futures_grain
{
    ProjectionFuture _parked;
    ProjectionFuture _pending;
    ProjectionFutures _grain;
    int _count;
    ParkedFutureListing[] _listings;

    async Task Establish()
    {
        _parked = Reference(1);
        _pending = Reference(2);
        var previous = await Activate();
        await previous.AddFutureReference(_parked, pinned: false);
        await previous.AddFutureReference(_pending, pinned: false);
        await previous.ReportNotApplicable(_parked.Id, ParkReason.ChildPathNotFound, _currentSequence);
    }

    async Task Because()
    {
        _grain = await Activate(enabled: false);
        _count = await _grain.GetParkedCount();
        _listings = (await _grain.GetParked(0, 10)).ToArray();
    }

    [Fact] void should_count_the_parked_future() => _count.ShouldEqual(1);
    [Fact] void should_keep_its_reason() => _listings.Select(listing => (listing.Id, listing.Reason)).ShouldEqual([(_parked.Id, ParkReason.ChildPathNotFound)]);
    [Fact] async Task should_hold_only_the_other_as_pending() => (await _grain.GetFuturesWithReferences()).Select(future => future.Id).ShouldEqual([_pending.Id]);
}
