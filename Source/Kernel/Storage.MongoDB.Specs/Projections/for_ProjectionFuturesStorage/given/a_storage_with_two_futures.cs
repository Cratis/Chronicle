// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.given;

public abstract class a_storage_with_two_futures(MongoDBFixture fixture) : Schema.given.a_schema_database(fixture)
{
    protected static readonly DateTimeOffset _created = DateTimeOffset.Parse("2026-05-12T14:00:00Z");
    protected static readonly DateTimeOffset _parkedAt = DateTimeOffset.Parse("2026-05-14T09:00:00Z");
    protected static readonly ProjectionId _projectionId = "projection";
    protected readonly JsonSerializerOptions _json = new();
    protected ProjectionFuturesStorage _storage;
    protected Concepts.Projections.ProjectionFuture _first;
    protected Concepts.Projections.ProjectionFuture _second;

    protected IMongoCollection<BsonDocument> Documents => _namespace.GetCollection<BsonDocument>(WellKnownCollectionNames.ProjectionFutures);

    protected ProjectionFuturesStorage CreateStorage() => new(_database.GetEventStoreDatabase(Store).GetNamespaceDatabase(Namespace), _json);

    protected static Concepts.Projections.ProjectionFuture CreateFuture(ulong sequenceNumber)
    {
        dynamic content = new ExpandoObject();
        content.name = $"payload-{sequenceNumber}";
        return new(
            ProjectionFutureId.New(),
            _projectionId,
            new AppendedEvent(EventContext.Empty with { SequenceNumber = sequenceNumber, EventType = new("ChildCreated", 1) }, content),
            "parents",
            "children",
            "id",
            "id",
            new Key(42, ArrayIndexers.NoIndexers),
            _created);
    }

    protected static string NameOf(Concepts.Projections.ProjectionFuture future) => ((IDictionary<string, object?>)future.Event.Content)["name"]!.ToString()!;

    async Task Establish()
    {
        _storage = CreateStorage();
        _first = CreateFuture(10);
        _second = CreateFuture(20);
        await _storage.Save(_projectionId, _first);
        await _storage.Save(_projectionId, _second);
    }
}
