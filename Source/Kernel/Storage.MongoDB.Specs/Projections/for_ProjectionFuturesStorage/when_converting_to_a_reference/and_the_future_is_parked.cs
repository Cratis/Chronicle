// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_converting_to_a_reference;

[Collection(MongoDBCollection.Name)]
public class and_the_future_is_parked(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    string _raw;
    int _converted;
    int _pending;
    ParkedProjectionFuture _parked;

    async Task Establish() => await _storage.Park(_projectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

    async Task Because()
    {
        _converted = await _storage.ConvertToReference(_projectionId, ReferenceTo(_future));
        _raw = await Raw(_future.Id);
        _pending = (await _storage.GetForProjection(_projectionId)).Count();
        _parked = (await _storage.GetParked(_projectionId, 0, 10)).Single();
    }

    [Fact] void should_report_the_future_as_converted() => _converted.ShouldEqual(1);
    [Fact] void should_leave_no_content_in_the_stored_row() => _raw.ShouldNotContain(Person);
    [Fact] void should_not_make_the_future_pending() => _pending.ShouldEqual(0);
    [Fact] void should_store_the_reference() => (_parked.Future.IsReference, _parked.Future.EventSequenceId).ShouldEqual((true, _eventSequenceId));
    [Fact] void should_keep_the_reason_and_time() => (_parked.Reason, _parked.ParkedAt).ShouldEqual((ParkReason.RetryFailedAfterAge, _parkedAt));
    [Fact] void should_keep_the_created_time() => _parked.Future.Created.ShouldEqual(_created);
}
