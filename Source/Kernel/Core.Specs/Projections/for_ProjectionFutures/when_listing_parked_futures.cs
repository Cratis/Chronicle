// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_listing_parked_futures : given.a_parking_futures_grain
{
    ProjectionFuture _future;
    ParkedFutureListing[] _listings;
    ParkedFutureListing[] _page;

    async Task Establish()
    {
        _future = Future(1, 10);
        await Park(_future, Reference(2));
    }

    async Task Because()
    {
        var grain = await Activate(release: _belowTheFloor);
        _listings = (await grain.GetParked(0, 10)).ToArray();
        _page = (await grain.GetParked(1, 1)).ToArray();
    }

    [Fact] void should_describe_the_parked_future() => _listings.Single(listing => listing.Id == _future.Id).ShouldEqual(
        new ParkedFutureListing(_future.Id, 1, new("child", 1), null, ParkReason.RetryFailedAfterAge, given.FuturesTelemetry.Now, _future.Created));
    [Fact] void should_not_reveal_content_or_whose_data_it_is() => string.Join(';', _listings.AsEnumerable()).Contains("fictional-").ShouldBeFalse();
    [Fact] void should_return_the_requested_page() => _page.Select(listing => listing.Id).ShouldEqual([_listings[1].Id]);
}
