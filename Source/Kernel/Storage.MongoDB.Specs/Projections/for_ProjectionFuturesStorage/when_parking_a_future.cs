// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_parking_a_future(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    IEnumerable<Concepts.Projections.ProjectionFuture> _pending;
    IEnumerable<ParkedProjectionFuture> _parked;
    IEnumerable<ParkedFutureReference> _references;
    int _count;

    async Task Because()
    {
        await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

        // A fresh storage proves the parked state is persisted, not cached.
        var reloaded = CreateStorage();
        _pending = await reloaded.GetForProjection(_projectionId);
        _parked = await reloaded.GetParked(_projectionId, 0, 10);
        _references = await reloaded.GetParkedIdsForEvent(_projectionId, 10);
        _count = await reloaded.CountParked(_projectionId);
    }

    [Fact] void should_leave_only_the_other_future_pending() => _pending.Select(_ => _.Id).ShouldEqual([_second.Id]);
    [Fact] void should_count_the_parked_future_once() => _count.ShouldEqual(1);
    [Fact] void should_keep_the_reason_and_time() => (_parked.Single().Reason, _parked.Single().ParkedAt).ShouldEqual((ParkReason.RetryFailedAfterAge, _parkedAt));
    [Fact] void should_keep_the_full_future() => NameOf(_parked.Single().Future).ShouldEqual("payload-10");
    [Fact] void should_keep_the_event_identity() => _parked.Single().Future.Event.Context.SequenceNumber.ShouldEqual(new EventSequenceNumber(10));
    [Fact] void should_find_the_parked_future_by_its_event() => _references.ShouldEqual([new ParkedFutureReference(_first.Id, new Concepts.Events.EventType("ChildCreated", 1), EventSourceId: _first.Event.Context.EventSourceId)]);
}
