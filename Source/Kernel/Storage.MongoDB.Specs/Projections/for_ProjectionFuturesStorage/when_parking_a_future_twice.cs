// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_parking_a_future_twice(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    int _first;
    int _second;
    ParkedProjectionFuture _parked;

    async Task Because()
    {
        _first = await _storage.Park(_projectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        _second = await _storage.Park(_projectionId, _future.Id, ParkReason.PendingCapExceeded, _later);
        _parked = (await _storage.GetParked(_projectionId, 0, 10)).Single();
    }

    [Fact] void should_report_the_future_as_parked_the_first_time() => _first.ShouldEqual(1);
    [Fact] void should_report_nothing_parked_the_second_time() => _second.ShouldEqual(0);
    [Fact] void should_keep_the_first_reason_and_time() => (_parked.Reason, _parked.ParkedAt).ShouldEqual((ParkReason.RetryFailedAfterAge, _parkedAt));
}
