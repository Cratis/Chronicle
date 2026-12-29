// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_readmitting_parked_and_pending_futures(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    Concepts.Projections.ProjectionFuture _pending;
    int _readmitted;
    IDictionary<ProjectionFutureId, DateTimeOffset> _createdById;

    async Task Establish()
    {
        _pending = CreateFuture(20);
        await _storage.Save(_projectionId, _pending);
        await _storage.Park(_projectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
    }

    async Task Because()
    {
        _readmitted = await _storage.Readmit(_projectionId, [_future.Id, _pending.Id, ProjectionFutureId.New()], _later);
        _createdById = (await _storage.GetForProjection(_projectionId)).ToDictionary(_ => _.Id, _ => _.Created);
    }

    [Fact] void should_report_only_the_parked_future_as_readmitted() => _readmitted.ShouldEqual(1);
    [Fact] void should_restart_the_age_of_the_parked_future() => _createdById[_future.Id].ShouldEqual(_later);
    [Fact] void should_leave_the_pending_future_untouched() => _createdById[_pending.Id].ShouldEqual(_created);
}
