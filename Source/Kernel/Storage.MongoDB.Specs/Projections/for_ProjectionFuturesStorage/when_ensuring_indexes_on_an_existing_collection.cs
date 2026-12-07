// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_ensuring_indexes_on_an_existing_collection(MongoDBFixture fixture) : Schema.given.a_schema_database(fixture)
{
    readonly ProjectionFutureId _id = ProjectionFutureId.New();
    IReadOnlyList<BsonDocument> _startedUp;
    IReadOnlyList<BsonDocument> _ensuredByStorage;
    Concepts.Projections.ProjectionFuture _restored;

    async Task Establish() => await _namespace.GetCollection<ProjectionFuture>(WellKnownCollectionNames.ProjectionFutures).InsertOneAsync(new(
        _id,
        "projection",
        new Event(42, new EventType("ChildCreated", 1), "child", new BsonDocument()),
        "parents",
        "children",
        "id",
        "id",
        "parent",
        DateTimeOffset.UtcNow));

    async Task Because()
    {
        await _provisioner.Migrate([Store]);
        _startedUp = await Indexes(_namespace, WellKnownCollectionNames.ProjectionFutures);

        // Also exercise the runtime fallback against a collection with only the default index.
        var collection = _namespace.GetCollection<ProjectionFuture>(WellKnownCollectionNames.ProjectionFutures);
        await collection.Indexes.DropAllAsync();
        var storage = new ProjectionFuturesStorage(_database.GetEventStoreDatabase(Store).GetNamespaceDatabase(Namespace), new JsonSerializerOptions());
        _restored = (await storage.GetForProjection("projection")).Single();
        _ensuredByStorage = await Indexes(_namespace, WellKnownCollectionNames.ProjectionFutures);
    }

    [Fact] void should_provision_the_indexes_on_startup() => ShouldHaveIndexes(_startedUp);
    [Fact] void should_ensure_the_indexes_when_reading() => ShouldHaveIndexes(_ensuredByStorage);
    [Fact] void should_preserve_the_legacy_future() => _restored.Id.ShouldEqual(_id);

    static void ShouldHaveIndexes(IReadOnlyList<BsonDocument> indexes)
    {
        indexes.Single(index => index["name"] == "projectionId")["key"].AsBsonDocument.Names.ToArray().ShouldEqual(["projectionId"]);
        indexes.Single(index => index["name"] == "projectionId_parentPath_canonicalParentKey")["key"].AsBsonDocument.Names.ToArray().ShouldEqual(["projectionId", "parentPath", "canonicalParentKey"]);
    }
}
