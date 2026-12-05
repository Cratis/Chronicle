// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_listing_parked_futures : given.a_storage_with_two_futures
{
    [Fact]
    public async Task should_return_every_parked_future_exactly_once_across_pages()
    {
        await _storage.Park(_future.ProjectionId, _second.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

        var firstPage = await _storage.GetParked(_future.ProjectionId, 0, 1);
        var secondPage = await _storage.GetParked(_future.ProjectionId, 1, 1);
        var thirdPage = await _storage.GetParked(_future.ProjectionId, 2, 1);

        firstPage.Concat(secondPage).Select(_ => _.Future.Id.Value).Order().ShouldEqual(new[] { _future.Id.Value, _second.Id.Value }.Order());
        thirdPage.ShouldBeEmpty();
    }
}
