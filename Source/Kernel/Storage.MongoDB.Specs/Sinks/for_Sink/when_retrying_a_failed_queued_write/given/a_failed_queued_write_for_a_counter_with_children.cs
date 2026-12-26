// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Expressions;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using SinkFailure = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_retrying_a_failed_queued_write.given;

/// <summary>
/// A projection with a root counter and children lost the queued write of event 10, and event 11 followed.
/// </summary>
/// <remarks>
/// The projection engine, its pipeline, the sink, the rejected bulk write and the failed partition bookkeeping are the real ones.
/// The observer grain and its retry job are not run. <see cref="ReportAndRetry"/> stands for them: it registers the failure, handles every
/// event of the partition from the recorded retry start outside a bulk window, and then clears the failure.
/// </remarks>
/// <param name="fixture">The MongoDB server to run against.</param>
public class a_failed_queued_write_for_a_counter_with_children(MongoDBFixture fixture) : Specification
{
    const string Partition = "root";
    const string SchemaJson = """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "total":{"type":"integer","format":"int32"},
          "notes":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"edits":{"type":"integer","format":"int32"}}}}
        }}
        """;

    static readonly EventType _noteEdited = new("NoteEdited", 1);

    protected SinkFailure[] _failures;
    protected BsonDocument _document;
    readonly FailedPartitions _failedPartitions = new();
    AppendedEvent[] _events = [EditAt(1UL, "note-1"), EditAt(10UL, "note-2"), EditAt(11UL, "note-2")];
    MongoSinkHarness _harness;
    IProjection _projection;
    ProjectionPipeline _pipeline;
    IMongoCollection<BsonDocument> _collection;

    protected int Total => _document["total"].ToInt32();
    protected IEnumerable<string> Notes => _document["notes"].AsBsonArray.Select(note => $"{note["_id"].AsString}: {note["edits"].ToInt32()}");

    async Task Establish()
    {
        _harness = new() { Fixture = fixture };
        var readModel = new ReadModelDefinition(
            "counted_roots",
            "counted_roots",
            "Counted roots",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(SchemaJson) },
            []);
        var sink = _harness.CreateSink(readModel);
        _collection = new SinkCollections(readModel, _harness.Database).GetCollection();
        await CreatePipeline(readModel, sink);

        await _pipeline.Handle(_events[0]);
        _failures = await LoseTheQueuedWriteOf(_events[1]);
    }

    void Destroy()
    {
        (_projection as IDisposable)?.Dispose();
        _harness.Dispose();
    }

    protected async Task ReportAndRetry()
    {
        foreach (var failure in _failures)
        {
            var retryStart = Register(failure);
            foreach (var @event in EventsFrom(retryStart))
            {
                (await _pipeline.Handle(@event)).FailedPartitions.ShouldBeEmpty();
            }

            _failedPartitions.Remove(failure.EventSourceId);
        }
    }

    protected async Task RetryInsideAnOpenWindowThatRejectsTheLastEvent(EventSequenceNumber lastEvent)
    {
        _events = [.. _events, EditAt(lastEvent, "note-2")];
        var failure = _failures.Single();
        var retryStart = Register(failure);

        await ValidateWith(new BsonDocument("total", new BsonDocument("$lt", 4)));
        await _pipeline.BeginBulk();
        foreach (var @event in EventsFrom(retryStart))
        {
            await _pipeline.Handle(@event);
        }

        _failures = (await _pipeline.FlushBulk()).FailedPartitions.ToArray();
        await _pipeline.EndBulk();
        await ValidateWith(new BsonDocument());
    }

    protected async Task ReadDocument() => _document = await _collection.Find(Builders<BsonDocument>.Filter.Eq("_id", Partition)).SingleAsync();

    static AppendedEvent EditAt(EventSequenceNumber sequenceNumber, string note)
    {
        dynamic content = new ExpandoObject();
        content.id = note;
        return new(EventContext.EmptyWithEventSourceId(Partition) with { EventType = _noteEdited, SequenceNumber = sequenceNumber }, content);
    }

    static ProjectionDefinition DefinitionFor(ReadModelDefinition readModel) => new(
        ProjectionOwner.Client,
        EventSequenceId.Log,
        "counted",
        readModel.Identifier,
        true,
        true,
        new(),
        new Dictionary<EventType, FromDefinition>
        {
            [_noteEdited] = new(new Dictionary<PropertyPath, string> { [(PropertyPath)"total"] = WellKnownExpressions.Count }, WellKnownExpressions.EventSourceId, null)
        },
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>
        {
            [(PropertyPath)"notes"] = new(
                "id",
                new Dictionary<EventType, FromDefinition>
                {
                    [_noteEdited] = new(new Dictionary<PropertyPath, string> { [(PropertyPath)"edits"] = WellKnownExpressions.Count }, "id", WellKnownExpressions.EventSourceId)
                },
                new Dictionary<EventType, JoinDefinition>(),
                new Dictionary<PropertyPath, ChildrenDefinition>(),
                new(new Dictionary<PropertyPath, string>(), false),
                new Dictionary<EventType, RemovedWithDefinition>(),
                new Dictionary<EventType, RemovedWithJoinDefinition>(),
                AutoMap: AutoMap.Disabled)
        },
        [],
        new(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>(),
        AutoMap: AutoMap.Disabled);

    async Task CreatePipeline(ReadModelDefinition readModel, ISink sink)
    {
        var formats = new TypeFormats();
        var keys = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var values = new EventValueProviderExpressionResolvers(formats, NullLogger<EventValueProviderExpressionResolvers>.Instance);
        var sequence = Substitute.For<IEventSequenceStorage>();
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore("store").GetNamespace("namespace").GetEventSequence(EventSequenceId.Log).Returns(sequence);
        var factory = new ProjectionFactory(
            new ReadModelPropertyExpressionResolvers(values, formats, NullLogger<ReadModelPropertyExpressionResolvers>.Instance),
            values,
            new KeyExpressionResolvers(values, keys, NullLogger<KeyExpressionResolvers>.Instance),
            new Cratis.Chronicle.Json.ExpandoObjectConverter(formats),
            keys,
            storage,
            NullLogger<ProjectionFactory>.Instance);
        _projection = await factory.Create("store", "namespace", DefinitionFor(readModel), readModel, []);

        var changes = Substitute.For<IChangesetStorage>();
        ICanPerformProjectionPipelineStep[] steps =
        [
            new ResolveKey(sequence, sink, formats, NullLogger<ResolveKey>.Instance),
            new SetInitialState(sink, NullLogger<SetInitialState>.Instance),
            new HandleEvent(sequence, sink, NullLogger<HandleEvent>.Instance),
            new SaveChanges(sink, changes, true, NullLogger<SaveChanges>.Instance)
        ];
        _pipeline = new(_projection, sink, changes, new ObjectComparer(), steps, new ProjectionHandleLock(), Substitute.For<IReplayScopedCache>(), NullLogger<ProjectionPipeline>.Instance, () => Task.CompletedTask);
    }

    EventSequenceNumber Register(SinkFailure failure) => _failedPartitions
        .RegisterAttempt(failure.EventSourceId, failure.EventSequenceNumber, [failure.Reason], string.Empty, observerType: ObserverType.Projection)
        .GetRetryStartFor(ObserverType.Projection);

    IEnumerable<AppendedEvent> EventsFrom(EventSequenceNumber start) => _events.Where(_ => _.Context.SequenceNumber >= start);

    async Task<SinkFailure[]> LoseTheQueuedWriteOf(AppendedEvent @event)
    {
        await ValidateWith(new BsonDocument("total", new BsonDocument("$lt", 2)));
        await _pipeline.BeginBulk();
        await _pipeline.Handle(@event);
        var failures = (await _pipeline.EndBulk()).ToArray();
        await ValidateWith(new BsonDocument());
        return failures;
    }

    Task ValidateWith(BsonDocument validator) => _harness.Database.RunCommandAsync<BsonDocument>(new BsonDocument
    {
        ["collMod"] = _collection.CollectionNamespace.CollectionName,
        ["validator"] = validator
    });
}
