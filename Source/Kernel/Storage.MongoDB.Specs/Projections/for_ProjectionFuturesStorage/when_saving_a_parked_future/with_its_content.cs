// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_saving_a_parked_future;

[Collection(MongoDBCollection.Name)]
public class with_its_content(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    int _pending;
    ParkedProjectionFuture _parked;

    async Task Establish() => await _storage.Park(_projectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

    async Task Because()
    {
        await _storage.Save(_projectionId, _future with { ParentPath = "other-parents" });
        _pending = (await _storage.GetForProjection(_projectionId)).Count();
        _parked = (await _storage.GetParked(_projectionId, 0, 10)).Single();
    }

    [Fact] void should_not_make_the_future_pending() => _pending.ShouldEqual(0);
    [Fact] void should_keep_the_reason_and_time() => (_parked.Reason, _parked.ParkedAt).ShouldEqual((ParkReason.RetryFailedAfterAge, _parkedAt));
    [Fact] void should_store_what_was_saved() => _parked.Future.ParentPath.Path.ShouldEqual("other-parents");
    [Fact] void should_store_the_content_as_it_is() => ((IDictionary<string, object?>)_parked.Future.Event.Content)["expression"]!.ToString().ShouldEqual("$created");
    [Fact] void should_not_store_it_as_a_reference() => _parked.Future.IsReference.ShouldBeFalse();
}
