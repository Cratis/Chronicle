// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_redacting;

[PerFactSpecificationLifecycle]
[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_marker_has_legacy_revisions(ReplicaSetMongoDBFixture fixture) : given.a_replica_set_event_sequence_storage(fixture)
{
    static readonly FilterDefinition<Event> _eventAtZero = Builders<Event>.Filter.Eq<EventSequenceNumber>(e => e.SequenceNumber, 0);
    CorrelationId _markerCorrelation;

    async Task Establish()
    {
        _markerCorrelation = CorrelationId.New();
        (await _storage.AppendMany([EventAt(0)])).IsSuccess.ShouldBeTrue();
        await _storage.Redact(0, "first redaction", _markerCorrelation, [], [], DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_remove_legacy_hashes_and_revisions_without_replacing_the_marker(bool bySource, bool withRevisions)
    {
        var revisions = new[] { "first revision", "second revision" }.Select(value => new EventRevision(
            EventTypeGeneration.First,
            CorrelationId.New(),
            [],
            IdentityId.NotSet,
            DateTimeOffset.UtcNow,
            new Dictionary<string, BsonDocument> { ["1"] = new BsonDocument("name", value) },
            new Dictionary<string, string>())).ToArray();
        await _collection.UpdateOneAsync(_eventAtZero, Builders<Event>.Update
            .Set(e => e.Revisions, withRevisions ? revisions : [])
            .Set(e => e.ContentHashes, new Dictionary<string, string> { ["1"] = "original-content-hash" }));

        if (bySource)
        {
            (await _storage.Redact("some-source", "second redaction", null, CorrelationId.New(), [], [], DateTimeOffset.UtcNow)).ShouldBeEmpty();
        }
        else
        {
            (await _storage.Redact(0, "second redaction", CorrelationId.New(), [], [], DateTimeOffset.UtcNow)).Context.EventType.Id.ShouldEqual(GlobalEventTypes.Redaction);
        }

        var stored = await _collection.Find(_eventAtZero).SingleAsync();
        stored.CorrelationId.ShouldEqual(_markerCorrelation);
        stored.Revisions.ShouldBeEmpty();
        stored.ContentHashes.ShouldBeEmpty();
    }
}
