// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Projections;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_scanning_past_an_unreadable_parked_future(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    static readonly ProjectionFutureId _badId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    static readonly ProjectionFutureId _laterId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    IEnumerable<ParkedFutureScanEntry> _page;

    async Task Establish()
    {
        await _storage.Save(_projectionId, CreateFuture(11) with { Id = _badId });
        await _storage.Save(_projectionId, CreateFuture(12) with { Id = _laterId });
        await _storage.Park(_projectionId, _badId, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_projectionId, _laterId, ParkReason.RetryFailedAfterAge, _parkedAt);
        var row = await Document(_badId);
        row["context"] = new BsonString("not an event context");
        await Documents.ReplaceOneAsync(new BsonDocument("_id", row["_id"]), row);
    }

    async Task Because() => _page = await _storage.GetParkedAfter(_projectionId, null, 2);

    [Fact] void should_return_metadata_for_both_rows() => _page.ShouldEqual([new(_badId, 11, true), new(_laterId, 12, true)]);
}
