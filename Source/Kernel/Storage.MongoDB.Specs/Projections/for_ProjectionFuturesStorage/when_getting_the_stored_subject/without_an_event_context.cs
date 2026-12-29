// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Projections;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_getting_the_stored_subject;

[Collection(MongoDBCollection.Name)]
public class without_an_event_context(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    StoredFutureSubject? _subject;

    async Task Establish()
    {
        var document = await Document(_future.Id);
        document.Remove("context");
        await Documents.ReplaceOneAsync(new BsonDocument("_id", document["_id"]), document);
    }

    async Task Because() => _subject = await _storage.GetStoredSubject(_projectionId, _future.Id);

    [Fact] void should_report_that_the_context_is_missing() => _subject.ShouldEqual(new StoredFutureSubject(null, Source, false));
}
