// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_parking_a_future : given.a_storage_with_two_futures
{
    IEnumerable<ProjectionFuture> _pending;
    IEnumerable<ParkedProjectionFuture> _parked;
    IEnumerable<ParkedFutureReference> _references;
    int _count;

    async Task Because()
    {
        await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

        // A fresh storage proves the parked state is persisted, not cached.
        var reloaded = Reload();
        _pending = await reloaded.GetForProjection(_future.ProjectionId);
        _parked = await reloaded.GetParked(_future.ProjectionId, 0, 10);
        _references = await reloaded.GetParkedIdsForEvent(_future.ProjectionId, 42);
        _count = await reloaded.CountParked(_future.ProjectionId);
    }

    [Fact] void should_leave_only_the_other_future_pending() => _pending.Select(_ => _.Id).ShouldEqual([_second.Id]);
    [Fact] void should_count_the_parked_future_once() => _count.ShouldEqual(1);
    [Fact] void should_keep_the_reason_and_time() => (_parked.Single().Reason, _parked.Single().ParkedAt).ShouldEqual((ParkReason.RetryFailedAfterAge, _parkedAt));
    [Fact] void should_keep_the_full_future() => ((IDictionary<string, object?>)_parked.Single().Future.Event.Content)["name"]!.ToString().ShouldEqual("payload-of-the-first");
    [Fact] void should_keep_the_event_identity() => _parked.Single().Future.Event.Context.SequenceNumber.ShouldEqual(new EventSequenceNumber(42));
    [Fact] void should_find_the_parked_future_by_its_event() => _references.ShouldEqual([new ParkedFutureReference(_future.Id, new EventType("ChildCreated", 3), EventSourceId: _future.Event.Context.EventSourceId)]);
}
