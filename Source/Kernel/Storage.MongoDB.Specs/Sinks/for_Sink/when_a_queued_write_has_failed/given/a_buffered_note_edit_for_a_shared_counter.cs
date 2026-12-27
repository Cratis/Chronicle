// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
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

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed.given;

/// <summary>
/// A real projection counts note edits on documents that can be shared by multiple event sources.
/// Event 10 of source p is buffered and will be rejected by MongoDB when the batch is sent.
/// </summary>
/// <param name="fixture">The MongoDB server to run against.</param>
public class a_buffered_note_edit_for_a_shared_counter(MongoDBFixture fixture) : for_Sink.given.a_mongo_sink_with_partition_retries(fixture)
{
    const string SchemaJson = """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "total":{"type":"integer","format":"int32"},
          "lastEdit":{"type":"string"},
          "notes":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"edits":{"type":"integer","format":"int32"}}}}
        }}
        """;

    protected const string SharedDocument = "shared";

    static readonly EventType _noteEdited = new("NoteEdited", 1);

    IProjection? _projection;
    ProjectionPipeline _pipeline = default!;
    Func<ProjectionEventContext, Task<bool>>? _atWriteBoundary;

    async Task Establish()
    {
        var readModel = await CreateSink(ReadModelObserverType.Projection, SchemaJson);
        await CreatePipeline(readModel);
        await Handle(EditAt("p", 1UL));
        await ValidateWith(new BsonDocument("lastEdit", new BsonDocument("$ne", "rejected")));
        await _pipeline.BeginBulk();
        await Handle(EditAt("p", 10UL, note: "note-2"));
    }

    void Destroy() => (_projection as IDisposable)?.Dispose();

    protected static AppendedEvent EditAt(EventSourceId source, EventSequenceNumber position, string document = SharedDocument, string note = "note-1")
    {
        var content = new ExpandoObject();
        var properties = (IDictionary<string, object?>)content;
        properties["document"] = document;
        properties["id"] = note;
        properties["tag"] = position.Value == 10UL ? "rejected" : "accepted";
        return new(EventContext.EmptyWithEventSourceId(source) with { EventType = _noteEdited, SequenceNumber = position }, content);
    }

    protected Task Handle(AppendedEvent @event) => Deliver(@event, HandleInPipeline);

    protected Task HandleImmediately(AppendedEvent @event) => HandleAtWriteBoundary(@event, async context =>
    {
        var failures = await Sink.ApplyChangesImmediately(context.Key, context.Changeset, context.Event.Context.SequenceNumber, SinkWriteMode.Always);
        foreach (var failure in failures) context.AddFailedPartition(failure);
        return true;
    });

    protected Task HandleAfterAnotherPartitionDrains(AppendedEvent @event) => HandleAtWriteBoundary(@event, async _ =>
    {
        await DrainWith(EditAt("drain", 14UL, "unrelated"), "unrelated");
        return false;
    });

    protected async Task CloseAndRetry(bool removeValidator = true)
    {
        Record(await _pipeline.EndBulk());
        if (removeValidator) await ValidateWith(new BsonDocument());
        await RetryReportedPartitions();
    }

    protected async Task<int> Total(string document = SharedDocument) => (await Document(document))["total"].ToInt32();

    protected async Task<int> EditsTo(string note) => (await Document(SharedDocument))["notes"].AsBsonArray
        .Single(child => child["_id"].AsString == note)["edits"].ToInt32();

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
            [_noteEdited] = new(new Dictionary<PropertyPath, string>
            {
                [(PropertyPath)"total"] = WellKnownExpressions.Count,
                [(PropertyPath)"lastEdit"] = "tag"
            }, "document", null)
        },
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>
        {
            [(PropertyPath)"notes"] = new(
                "id",
                new Dictionary<EventType, FromDefinition>
                {
                    [_noteEdited] = new(new Dictionary<PropertyPath, string> { [(PropertyPath)"edits"] = WellKnownExpressions.Count }, "id", "document")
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

    async Task CreatePipeline(ReadModelDefinition readModel)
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
            new Json.ExpandoObjectConverter(formats),
            keys,
            storage,
            NullLogger<ProjectionFactory>.Instance);
        _projection = await factory.Create("store", "namespace", DefinitionFor(readModel), readModel, []);

        var changes = Substitute.For<IChangesetStorage>();
        var save = new SaveChanges(Sink, changes, true, NullLogger<SaveChanges>.Instance);
        ICanPerformProjectionPipelineStep[] steps =
        [
            new ResolveKey(sequence, Sink, formats, NullLogger<ResolveKey>.Instance),
            new SetInitialState(Sink, NullLogger<SetInitialState>.Instance),
            new HandleEvent(sequence, Sink, NullLogger<HandleEvent>.Instance),
            new AtWriteBoundary(save, context => _atWriteBoundary?.Invoke(context) ?? Task.FromResult(false))
        ];
        _pipeline = new(_projection, Sink, changes, new ObjectComparer(), steps, new ProjectionHandleLock(), Substitute.For<IReplayScopedCache>(), NullLogger<ProjectionPipeline>.Instance, () => Task.CompletedTask);
    }

    async Task<IEnumerable<FailedPartition>> HandleInPipeline(AppendedEvent @event) =>
        (await _pipeline.Handle(@event)).FailedPartitions;

    async Task HandleAtWriteBoundary(AppendedEvent @event, Func<ProjectionEventContext, Task<bool>> write)
    {
        _atWriteBoundary = write;
        try
        {
            await Handle(@event);
        }
        finally
        {
            _atWriteBoundary = null;
        }
    }

    /// <summary>
    /// A deterministic interleave between reading and saving, without a second Handle holding the same projection lock.
    /// </summary>
    sealed class AtWriteBoundary(SaveChanges save, Func<ProjectionEventContext, Task<bool>> tryWrite) : ICanPerformProjectionPipelineStep
    {
        public async ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context) =>
            await tryWrite(context) ? context : await save.Perform(projection, context);
    }
}
