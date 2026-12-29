// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_listing_parked_futures(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    [Fact]
    public async Task should_return_every_parked_future_exactly_once_across_pages()
    {
        await _storage.Park(_projectionId, _second.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

        var firstPage = await _storage.GetParked(_projectionId, 0, 1);
        var secondPage = await _storage.GetParked(_projectionId, 1, 1);
        var thirdPage = await _storage.GetParked(_projectionId, 2, 1);

        firstPage.Concat(secondPage).Select(_ => _.Future.Id.Value).Order().ShouldEqual(new[] { _first.Id.Value, _second.Id.Value }.Order());
        thirdPage.ShouldBeEmpty();
    }
}
