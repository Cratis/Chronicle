// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Indexing.for_event_sequence_indexes;

[Collection(MongoDBCollection.Name)]
public class when_the_correlation_index_cannot_be_created(MongoDBFixture fixture) : given.a_real_namespace_database(fixture)
{
    IReadOnlyList<string> _indexes;
    long _eventCount;

    async Task Because()
    {
        var sequence = _database.GetEventSequenceCollectionFor(EventSequenceId.Log);
        var collectionName = sequence.CollectionNamespace.CollectionName;
        await sequence.Indexes.CreateOneAsync(new CreateIndexModel<Event>(
            Builders<Event>.IndexKeys.Ascending(eventEntry => eventEntry.CorrelationId),
            new CreateIndexOptions { Name = "operator_correlation" }));

        // MongoDB rejects an equivalent index under a different name.
        await _database.EnsureIndexesForEventSequence(EventSequenceId.Log);
        var events = _rawDatabase.GetCollection<BsonDocument>(collectionName);
        await events.InsertOneAsync(new BsonDocument("_id", 1L));
        _indexes = await IndexNamesFor(collectionName);
        _eventCount = await events.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
    }

    [Fact]
    void should_allow_the_first_write_with_required_indexes_but_without_the_optional_index()
    {
        _indexes.ShouldContain("type_sequenceNumber");
        _indexes.ShouldContain("operator_correlation");
        _indexes.ShouldNotContain("correlationId");
        _eventCount.ShouldEqual(1L);
    }
}
