// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionFuturesStorage;

public class when_parking_a_future : given.a_storage_with_two_futures
{
    IEnumerable<ProjectionFuture> _pending;
    IEnumerable<ParkedProjectionFuture> _parked;
    IEnumerable<ParkedFutureReference> _references;
    int _count;

    async Task Because()
    {
        await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        _pending = await _storage.GetForProjection(_projectionId);
        _parked = await _storage.GetParked(_projectionId, 0, 10);
        _references = await _storage.GetParkedIdsForEvent(_projectionId, 10);
        _count = await _storage.CountParked(_projectionId);
    }

    [Fact] void should_leave_only_the_other_future_pending() => _pending.Select(_ => _.Id).ShouldEqual([_second.Id]);
    [Fact] void should_count_the_parked_future_once() => _count.ShouldEqual(1);
    [Fact] void should_list_the_full_future_with_reason_and_time() => _parked.ShouldEqual([new ParkedProjectionFuture(_first, ParkReason.RetryFailedAfterAge, _parkedAt)]);
    [Fact] void should_find_the_parked_future_by_its_event() => _references.ShouldEqual([new ParkedFutureReference(_first.Id, new EventType("ChildCreated", 1), EventSourceId: _first.Event.Context.EventSourceId)]);
}
