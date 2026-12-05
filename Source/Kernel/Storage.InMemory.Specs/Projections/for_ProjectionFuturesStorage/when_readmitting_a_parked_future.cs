// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.InMemory.Projections.for_ProjectionFuturesStorage;

public class when_readmitting_a_parked_future : given.a_storage_with_two_futures
{
    ProjectionFuture _readmitted;
    int _parked;
    int _total;

    async Task Establish()
    {
        await _storage.Park(_projectionId, _first.Id, ParkReason.PendingCapExceeded, _parkedAt);
        await _storage.Park(_projectionId, _second.Id, ParkReason.PendingCapExceeded, _parkedAt);
    }

    async Task Because()
    {
        await _storage.Readmit(_projectionId, [_first.Id, ProjectionFutureId.New()], _parkedAt.AddHours(1));
        var pending = (await _storage.GetForProjection(_projectionId)).ToArray();
        _readmitted = pending.Single();
        _parked = await _storage.CountParked(_projectionId);
        _total = pending.Length + _parked;
    }

    [Fact] void should_make_only_the_named_future_pending() => _readmitted.Id.ShouldEqual(_first.Id);
    [Fact] void should_keep_the_payload() => _readmitted.ShouldEqual(_first with { Created = _parkedAt.AddHours(1) });
    [Fact] void should_restart_the_age_clock() => _readmitted.Created.ShouldEqual(_parkedAt.AddHours(1));
    [Fact] void should_leave_the_others_parked() => _parked.ShouldEqual(1);
    [Fact] void should_not_change_the_number_of_futures() => _total.ShouldEqual(2);
}
