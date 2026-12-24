// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_inspecting_parked_futures(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    static readonly ProjectionId _projectionWithoutParked = "projection-without-parked";

    /// <summary>The oldest instant has the latest local time, so comparing the times as text gives the wrong answer.</summary>
    static readonly DateTimeOffset _oldestParkedAt = _parkedAt.AddHours(-1).ToOffset(TimeSpan.FromHours(8));
    Concepts.Projections.ProjectionFuture _pending;
    Concepts.Projections.ProjectionFuture _reference;
    ParkedProjectionFuture[] _byIds;
    DateTimeOffset? _oldest;
    DateTimeOffset? _oldestWithoutParked;

    async Task Establish()
    {
        _pending = CreateFuture(20);
        _reference = ReferenceTo(CreateFuture(30));
        await _storage.Save(_projectionId, _pending);
        await _storage.Save(_projectionId, _reference);
        await _storage.Save(_projectionWithoutParked, CreateFuture(40) with { ProjectionId = _projectionWithoutParked });
        await _storage.Park(_projectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_projectionId, _reference.Id, ParkReason.ChildPathNotFound, _oldestParkedAt);
    }

    async Task Because()
    {
        _byIds = (await _storage.GetParkedByIds(_projectionId, [_reference.Id, _pending.Id, ProjectionFutureId.New()])).ToArray();
        _oldest = await _storage.GetOldestParkedAt(_projectionId);
        _oldestWithoutParked = await _storage.GetOldestParkedAt(_projectionWithoutParked);
    }

    [Fact] void should_return_only_the_parked_future_that_was_asked_for() => _byIds.Select(_ => _.Future.Id).ShouldEqual([_reference.Id]);
    [Fact] void should_return_its_reason_and_time() => (_byIds[0].Reason, _byIds[0].ParkedAt).ShouldEqual((ParkReason.ChildPathNotFound, _oldestParkedAt));
    [Fact] void should_return_the_oldest_parked_time() => _oldest.ShouldEqual(_oldestParkedAt);
    [Fact] void should_return_no_time_when_nothing_is_parked() => _oldestWithoutParked.ShouldBeNull();
}
