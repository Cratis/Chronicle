// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionFuturesStorage;

public class when_parking_a_future_that_does_not_exist : given.a_storage_with_two_futures
{
    int _pending;
    int _parked;

    async Task Because()
    {
        await _storage.Park(_projectionId, ProjectionFutureId.New(), ParkReason.ChildPathNotFound, _parkedAt);
        _pending = (await _storage.GetForProjection(_projectionId)).Count();
        _parked = await _storage.CountParked(_projectionId);
    }

    [Fact] void should_not_create_a_future() => _pending.ShouldEqual(2);
    [Fact] void should_not_park_anything() => _parked.ShouldEqual(0);
}
