// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_stripping_a_future;

[Collection(MongoDBCollection.Name)]
public class and_it_does_not_exist(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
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
