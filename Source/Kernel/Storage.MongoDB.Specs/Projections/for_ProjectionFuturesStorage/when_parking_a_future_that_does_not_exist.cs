// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_parking_a_future_that_does_not_exist(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    long _documents;
    int _parked;

    async Task Because()
    {
        await _storage.Park(_projectionId, ProjectionFutureId.New(), ParkReason.ChildPathNotFound, _parkedAt);
        _documents = await Documents.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
        _parked = await _storage.CountParked(_projectionId);
    }

    [Fact] void should_not_create_a_document() => _documents.ShouldEqual(2);
    [Fact] void should_not_park_anything() => _parked.ShouldEqual(0);
}
