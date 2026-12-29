// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.given;

public abstract class a_storage_with_a_personal_future(MongoDBFixture fixture) : Schema.given.a_schema_database(fixture)
{
    protected const string Person = "fictional-person";
    protected const string Source = "fictional-source";
    protected static readonly ProjectionId _projectionId = "projection";
    protected static readonly EventSequenceId _eventSequenceId = "fictional-inbox";
    protected static readonly DateTimeOffset _created = DateTimeOffset.Parse("2026-05-12T14:00:00Z");
    protected static readonly DateTimeOffset _parkedAt = DateTimeOffset.Parse("2026-05-14T09:00:00Z");
    protected static readonly DateTimeOffset _later = DateTimeOffset.Parse("2026-05-16T09:00:00Z");
    protected ProjectionFuturesStorage _storage;
    protected Concepts.Projections.ProjectionFuture _future;

    protected IMongoCollection<BsonDocument> Documents => _namespace.GetCollection<BsonDocument>(WellKnownCollectionNames.ProjectionFutures);

    protected static Concepts.Projections.ProjectionFuture CreateFuture(ulong sequenceNumber)
    {
        dynamic content = new ExpandoObject();
        content.name = Person;
        content.expression = "$created";
        var context = EventContext.Empty with
        {
            SequenceNumber = sequenceNumber,
            EventType = new("ChildCreated", 1),
            EventSourceId = Source,
            Subject = Person
        };
        return new(
            ProjectionFutureId.New(),
            _projectionId,
            new AppendedEvent(context, content),
            "parents",
            "children",
            "id",
            "id",
            new Key(Person, ArrayIndexers.NoIndexers),
            _created)
        {
            CanonicalParentKey = Person
        };
    }

    protected static Concepts.Projections.ProjectionFuture ReferenceTo(Concepts.Projections.ProjectionFuture future) =>

        // Still carries the content of the future, so that only the storage can be what leaves it out.
        future with
        {
            IsReference = true,
            EventSequenceId = _eventSequenceId,
            Created = _later
        };

    protected async Task<string> Raw(ProjectionFutureId id) => (await Document(id)).ToJson();

    protected async Task<BsonDocument> Document(ProjectionFutureId id) =>
        (await Documents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
            .Single(_ => BsonSerializer.Deserialize<ProjectionFuture>(_).Id == id);

    async Task Establish()
    {
        _storage = new(_database.GetEventStoreDatabase(Store).GetNamespaceDatabase(Namespace), new JsonSerializerOptions());
        _future = CreateFuture(10);
        await _storage.Save(_projectionId, _future);
    }
}
