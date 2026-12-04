// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_looking_up_by_awaited_parent(MongoDBFixture fixture) : Schema.given.a_schema_database(fixture)
{
    readonly ProjectionFutureId _match = ProjectionFutureId.New();
    readonly ProjectionFutureId _legacy = ProjectionFutureId.New();
    ProjectionFutureId[] _found;

    async Task Establish()
    {
        var matching = new ProjectionFuture(
            _match,
            "projection",
            new Event(42, new EventType("ChildCreated", 1), "child", new BsonDocument()),
            "parents",
            "children",
            "id",
            "id",
            42,
            DateTimeOffset.UtcNow)
        {
            CanonicalParentKey = "42"
        };
        var legacy = matching with { Id = _legacy, CanonicalParentKey = null };
        await _namespace.GetCollection<ProjectionFuture>(WellKnownCollectionNames.ProjectionFutures).InsertManyAsync([
            matching,
            legacy,
            matching with { Id = ProjectionFutureId.New(), ParentKey = 43, CanonicalParentKey = "43" },
            matching with { Id = ProjectionFutureId.New(), ParentPath = "otherParents" },
            legacy with { Id = ProjectionFutureId.New(), ParentPath = "otherParents" },
            matching with { Id = ProjectionFutureId.New(), ProjectionId = "other-projection" },
            legacy with { Id = ProjectionFutureId.New(), ProjectionId = "other-projection" }
        ]);
    }

    async Task Because()
    {
        var storage = new ProjectionFuturesStorage(_database.GetEventStoreDatabase(Store).GetNamespaceDatabase(Namespace), new JsonSerializerOptions());
        _found = (await storage.GetAwaiting("projection", new("parents"), "42")).Select(future => future.Id).ToArray();
    }

    [Fact] void should_only_find_the_matching_and_legacy_futures() => _found.ToHashSet().SetEquals([_match, _legacy]).ShouldBeTrue();
}
