// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.when_stripping_a_future;

public class and_it_does_not_exist : given.a_storage_with_a_personal_future
{
    int _stripped;
    int _parked;

    async Task Because()
    {
        _stripped = await _storage.StripAndPark(_projectionId, ProjectionFutureId.New(), ParkReason.ChildPathNotFound, _parkedAt);
        _parked = await _storage.CountParked(_projectionId);
    }

    [Fact] void should_report_nothing_stripped() => _stripped.ShouldEqual(0);
    [Fact] void should_not_store_a_parked_future() => _parked.ShouldEqual(0);
}
