// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_parking_a_future_that_does_not_exist : given.a_storage_with_two_futures
{
    int _rows;
    int _parked;

    async Task Because()
    {
        await _storage.Park(_future.ProjectionId, ProjectionFutureId.New(), ParkReason.ChildPathNotFound, _parkedAt);
        await using var context = CreateContext();
        _rows = await context.ProjectionFutures.CountAsync();
        _parked = await _storage.CountParked(_future.ProjectionId);
    }

    [Fact] void should_not_create_a_row() => _rows.ShouldEqual(2);
    [Fact] void should_not_park_anything() => _parked.ShouldEqual(0);
}
