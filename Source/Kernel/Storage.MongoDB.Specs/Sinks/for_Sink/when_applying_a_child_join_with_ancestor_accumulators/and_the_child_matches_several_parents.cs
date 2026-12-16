// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Expressions;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Changes;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_a_child_join_with_ancestor_accumulators;

[Collection(MongoDBCollection.Name)]
public class and_the_child_matches_several_parents(MongoDBFixture fixture) : Specification
{
    static readonly EventStoreName _eventStore = "event-store";
    static readonly EventStoreNamespaceName _namespace = "namespace";
    static readonly EventType _noteUpdated = new("NoteUpdated", EventTypeGeneration.First);
    readonly TypeFormats _formats = new();
    readonly ObjectComparer _comparer = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_increment_each_composite_keyed_parent_once(bool bulk)
    {
        var model = CreateReadModel();
        using var harness = new MongoSinkHarness { Fixture = fixture };
        using var sink = (Sink)harness.CreateSink(model);
        var collection = new SinkCollections(model, harness.Database).GetCollection();
        await collection.InsertManyAsync([Parent("a", 5L), Parent("b", 10L)]);
        if (bulk)
        {
            await sink.BeginBulk();
            var key = new Key(new { group = "a", serial = 1 }.AsExpandoObject(), ArrayIndexers.NoIndexers);
            var state = (await sink.FindOrDefault(key))!;
            var seed = new Changeset<AppendedEvent, ExpandoObject>(_comparer, Incoming("seed", 1), state);
            seed.SetProperties([PropertyMappers.FromEventValueProvider("cached", _ => true)], ArrayIndexers.NoIndexers);
            (await sink.ApplyChanges(key, seed, 1)).ShouldBeEmpty();
        }

        var holders = await sink.FindKeysHoldingChild(new("[notes]", "id", 42, ArrayIndexers.NoIndexers));
        holders.Count.ShouldEqual(2);
        foreach (var holder in holders)
        {
            (await sink.FindOrDefault(holder)).ShouldNotBeNull();
        }

        var events = Substitute.For<IEventSequenceStorage>();
        using var projection = (Projection)await CreateProjection(model, events);
        var incoming = projection.ForProjection(Incoming("child-stream", 2));
        var context = ProjectionEventContext.Empty(_comparer, incoming) with
        {
            OperationType = projection.GetOperationTypeFor(_noteUpdated),
            GenerationDelivery = projection.GenerationDelivery
        };
        context = await new ResolveKey(events, sink, _formats, NullLogger<ResolveKey>.Instance).Perform(projection, context);
        context = await new SetInitialState(sink, NullLogger<SetInitialState>.Instance).Perform(projection, context);
        context = await new HandleEvent(events, sink, NullLogger<HandleEvent>.Instance).Perform(projection, context);
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        var history = harness.Database.GetCollection<ReadModelChangeset>("alerts-changes");
        database.GetCollection<ReadModelChangeset>("alerts-changes").Returns(history);
        context = await new SaveChanges(sink, new ChangesetStorage(database), false, NullLogger<SaveChanges>.Instance).Perform(projection, context);
        context.FailedPartitions.ShouldBeEmpty();
        if (bulk) (await sink.EndBulk()).ShouldBeEmpty();

        var documents = await collection.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
        documents.Count.ShouldEqual(2);
        (await history.CountDocumentsAsync(FilterDefinition<ReadModelChangeset>.Empty)).ShouldEqual(2L);
        documents.Single(doc => doc["_id"]["group"] == "a")["count"].ToInt64().ShouldEqual(6L);
        documents.Single(doc => doc["_id"]["group"] == "b")["count"].ToInt64().ShouldEqual(11L);
    }

    static BsonDocument Parent(string group, long count) => new()
    {
        ["_id"] = new BsonDocument { ["group"] = group, ["serial"] = 1 },
        ["count"] = count,
        ["notes"] = new BsonArray { new BsonDocument("_id", 42), new BsonDocument("_id", 42) }
    };

    static AppendedEvent Incoming(string source, EventSequenceNumber sequenceNumber) => new(
        EventContext.EmptyWithEventSourceId(source) with { EventType = _noteUpdated, SequenceNumber = sequenceNumber },
        new { noteId = 42 }.AsExpandoObject());

    static ReadModelDefinition CreateReadModel() => new(
        "Alert",
        "alerts",
        "Alert",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson("""
                {"type":"object","properties":{
                  "id":{"type":"object","properties":{"group":{"type":"string"},"serial":{"type":"integer"}}},
                  "count":{"type":"integer","format":"int64"},"cached":{"type":"boolean"},
                  "notes":{"type":"array","items":{"type":"object","properties":{"id":{"type":"integer"}}}}
                }}
                """)
        },
        []);

    Task<IProjection> CreateProjection(ReadModelDefinition model, IEventSequenceStorage events)
    {
        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        storage.GetEventStore(_eventStore).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(_namespace).Returns(namespaceStorage);
        namespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(events);
        var keys = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var values = new EventValueProviderExpressionResolvers(_formats, NullLogger<EventValueProviderExpressionResolvers>.Instance);
        var factory = new ProjectionFactory(
            new ReadModelPropertyExpressionResolvers(values, _formats, NullLogger<ReadModelPropertyExpressionResolvers>.Instance),
            values,
            new KeyExpressionResolvers(values, keys, NullLogger<KeyExpressionResolvers>.Instance),
            new Cratis.Chronicle.Json.ExpandoObjectConverter(_formats),
            keys,
            storage,
            NullLogger<ProjectionFactory>.Instance);
        var child = new ChildrenDefinition(
            "id",
            new Dictionary<EventType, FromDefinition>(),
            new Dictionary<EventType, JoinDefinition> { [_noteUpdated] = new("id", new Dictionary<PropertyPath, string>(), "noteId") },
            new Dictionary<PropertyPath, ChildrenDefinition>(),
            new(new Dictionary<PropertyPath, string>(), false),
            new Dictionary<EventType, RemovedWithDefinition>(),
            new Dictionary<EventType, RemovedWithJoinDefinition>(),
            AutoMap: AutoMap.Disabled);
        var definition = new ProjectionDefinition(
            ProjectionOwner.Client,
            EventSequenceId.Log,
            "Alerts",
            "Alert",
            true,
            true,
            new(),
            new Dictionary<EventType, FromDefinition>(),
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition> { ["notes"] = child },
            [],
            new(new Dictionary<PropertyPath, string> { ["count"] = "$count" }, true),
            new Dictionary<EventType, RemovedWithDefinition>(),
            new Dictionary<EventType, RemovedWithJoinDefinition>(),
            AutoMap: AutoMap.Disabled);
        return factory.Create(_eventStore, _namespace, definition, model, []);
    }
}
