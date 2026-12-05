// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_a_previous_release_reads_a_parked_future(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    legacy_future _read;

    async Task Establish() => await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);

    async Task Because()
    {
        // The v19.209.0 read: every document of the projection, no state filter, deserialized into the document of that release.
        var documents = await Documents.Find(new BsonDocument("projectionId", _projectionId.Value)).ToListAsync();
        _read = documents.Select(_ => BsonSerializer.Deserialize<legacy_future>(_)).Single(_ => _.Id == _first.Id);
    }

    [Fact] void should_ignore_the_additive_fields_under_the_storage_conventions() => BsonClassMap.LookupClassMap(typeof(legacy_future)).IgnoreExtraElements.ShouldBeTrue();
    [Fact] void should_return_the_content() => _read.Event.Content["name"].AsString.ShouldEqual("payload-10");
    [Fact] void should_return_the_event_identity() => (_read.Event.EventSequenceId.Value, _read.Event.EventType.Id.Value).ShouldEqual((10ul, "ChildCreated"));
    [Fact] void should_return_the_parent_key() => _read.ParentKey.ToString().ShouldEqual("42");
    [Fact] void should_return_the_created_time() => _read.Created.ShouldEqual(_created);

    record legacy_future(
        ProjectionFutureId Id,
        ProjectionId ProjectionId,
        Event Event,
        string ParentPath,
        string ChildPath,
        string IdentifiedByProperty,
        string ParentIdentifiedByProperty,
        object ParentKey,
        DateTimeOffset Created)
    {
        [BsonIgnoreIfNull]
        public BsonDocument? Context { get; init; }

        [BsonIgnoreIfNull]
        public string? CanonicalParentKey { get; init; }
    }
}
