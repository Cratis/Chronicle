// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Indexing.for_event_sequence_indexes;

[Collection(MongoDBCollection.Name)]
public class when_a_legacy_index_cannot_be_created(MongoDBFixture fixture) : given.a_real_namespace_database(fixture)
{
    IReadOnlyList<string> _indexesAtFirstUse;
    IReadOnlyList<string> _indexes;
    long _eventCount;

    async Task Because()
    {
        var sequence = _database.GetEventSequenceCollectionFor(EventSequenceId.Log);
        var collectionName = sequence.CollectionNamespace.CollectionName;
        await sequence.Indexes.CreateOneAsync(new CreateIndexModel<Event>(
            Builders<Event>.IndexKeys.Ascending(eventEntry => eventEntry.EventSourceId).Ascending(eventEntry => eventEntry.Type),
            new CreateIndexOptions { Name = "operator_source_type" }));

        // MongoDB rejects an equivalent index under a different name, so the first legacy index cannot be built.
        await _database.EnsureIndexesForEventSequence(EventSequenceId.Log);
        var events = _rawDatabase.GetCollection<BsonDocument>(collectionName);
        await events.InsertOneAsync(new BsonDocument("_id", 1L));
        _indexesAtFirstUse = await IndexNamesFor(collectionName);
        _eventCount = await events.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);

        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            _indexes = await IndexNamesFor(collectionName);
            if (_indexes.Contains("eventSourceId_eventTypeId_eventStreamType_eventStreamId"))
            {
                break;
            }
            await Task.Delay(25, wait.Token);
        }
    }

    [Fact] void should_allow_first_use_with_the_required_indexes() => _indexesAtFirstUse.ShouldContain("type_sequenceNumber");
    [Fact] void should_allow_the_first_write() => _eventCount.ShouldEqual(1L);
    [Fact] void should_not_create_the_blocked_legacy_index() => _indexes.ShouldNotContain("eventSourceId_eventTypeId");
    [Fact] void should_still_create_the_other_legacy_indexes() => _indexes.ShouldContain("eventStreamType_eventStreamId");
}
