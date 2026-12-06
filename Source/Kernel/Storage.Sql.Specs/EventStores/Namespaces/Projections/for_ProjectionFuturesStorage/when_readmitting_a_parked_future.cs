// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_readmitting_a_parked_future : given.a_storage_with_two_futures
{
    ProjectionFuture _readmitted;
    ProjectionFutureEntity _stored;
    int _parked;
    int _rows;

    async Task Establish()
    {
        await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.PendingCapExceeded, _parkedAt);
        await _storage.Park(_future.ProjectionId, _second.Id, ParkReason.PendingCapExceeded, _parkedAt);
    }

    async Task Because()
    {
        await _storage.Readmit(_future.ProjectionId, [_future.Id, ProjectionFutureId.New()], _parkedAt.AddHours(1));
        _readmitted = (await Reload().GetForProjection(_future.ProjectionId)).Single();
        _parked = await _storage.CountParked(_future.ProjectionId);
        await using var context = CreateContext();
        _rows = await context.ProjectionFutures.CountAsync();
        _stored = await context.ProjectionFutures.SingleAsync(_ => _.Id == _future.Id.Value.ToString());
    }

    [Fact] void should_make_only_the_named_future_pending() => _readmitted.Id.ShouldEqual(_future.Id);
    [Fact] void should_keep_the_payload() => ((IDictionary<string, object?>)_readmitted.Event.Content)["name"]!.ToString().ShouldEqual("payload-of-the-first");
    [Fact] void should_restart_the_age_clock() => _readmitted.Created.ShouldEqual(_parkedAt.AddHours(1));
    [Fact] void should_clear_the_parked_state() => (_stored.State, _stored.ParkedAt, _stored.ParkReason).ShouldEqual((null, null, null));
    [Fact] void should_leave_the_others_parked() => _parked.ShouldEqual(1);
    [Fact] void should_not_change_the_number_of_rows() => _rows.ShouldEqual(2);
}
