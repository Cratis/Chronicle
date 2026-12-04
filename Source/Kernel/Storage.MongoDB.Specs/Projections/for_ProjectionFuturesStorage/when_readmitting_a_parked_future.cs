// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_readmitting_a_parked_future(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    Concepts.Projections.ProjectionFuture _readmitted;
    BsonDocument _stored;
    int _parked;
    long _documents;

    async Task Establish()
    {
        await _storage.Park(_projectionId, _first.Id, ParkReason.PendingCapExceeded, _parkedAt);
        await _storage.Park(_projectionId, _second.Id, ParkReason.PendingCapExceeded, _parkedAt);
    }

    async Task Because()
    {
        await _storage.Readmit(_projectionId, [_first.Id, ProjectionFutureId.New()], _parkedAt.AddHours(1));
        _readmitted = (await CreateStorage().GetForProjection(_projectionId)).Single();
        _parked = await _storage.CountParked(_projectionId);
        _documents = await Documents.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
        _stored = (await Documents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync()).Single(_ => _["event"]["eventSequenceId"].ToInt64() == 10);
    }

    [Fact] void should_make_only_the_named_future_pending() => _readmitted.Id.ShouldEqual(_first.Id);
    [Fact] void should_keep_the_payload() => NameOf(_readmitted).ShouldEqual("payload-10");
    [Fact] void should_restart_the_age_clock() => _readmitted.Created.ShouldEqual(_parkedAt.AddHours(1));
    [Fact] void should_remove_the_parked_fields() => new[] { "state", "parkedAt", "parkReason" }.Any(_stored.Contains).ShouldBeFalse();
    [Fact] void should_leave_the_others_parked() => _parked.ShouldEqual(1);
    [Fact] void should_not_change_the_number_of_documents() => _documents.ShouldEqual(2);
}
