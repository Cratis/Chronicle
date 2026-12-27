// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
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
using IProjectionFutures = Cratis.Chronicle.Projections.IProjectionFutures;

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

    readonly ProjectionFutureId _waitingChange = ProjectionFutureId.New();
    IProjection? _projection;
    ProjectionPipeline _pipeline = default!;
    Func<ProjectionEventContext, Task<bool>>? _atWriteBoundary;
    bool _waitingChangeIsSaved;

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
        var result = await Sink.ApplyChangesFor(context.SinkEvent!, context.Key, context.Changeset, context.Event.Context.SequenceNumber, SinkWriteMode.Always, immediately: true);
        foreach (var failure in result.FailedPartitions) context.AddFailedPartition(failure);
        return true;
    });

    /// <summary>
    /// Handles an event while a job step flushes the window between the read and the write of the event.
    /// </summary>
    /// <param name="event">The event to handle.</param>
    /// <returns>Awaitable task.</returns>
    protected Task HandleWhileTheWindowIsFlushed(AppendedEvent @event) => HandleAtWriteBoundary(@event, async _ =>
    {
        await Flush();
        return false;
    });

    /// <summary>
    /// Handles an event whose changes also hold a join, every time it is delivered.
    /// </summary>
    /// <param name="event">The event to handle.</param>
    /// <returns>Awaitable task.</returns>
    protected Task HandleWithJoin(AppendedEvent @event) => HandleEveryDelivery(@event, context =>
    {
        context.Changeset.Add(new Joined(
            new ExpandoObject(),
            "no document has this last edit",
            "lastEdit",
            ArrayIndexers.NoIndexers,
            [new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("lastEdit", null, "joined")])])
        {
            HasKeyedFrom = true
        });
        return Task.FromResult(false);
    });

    /// <summary>
    /// Handles an event that also saves a change waiting for the shared document, until that change has been acknowledged as saved.
    /// </summary>
    /// <param name="event">The event to handle.</param>
    /// <returns>Awaitable task.</returns>
    protected Task HandleWithWaitingChange(AppendedEvent @event) => HandleEveryDelivery(@event, async context =>
    {
        if (_waitingChangeIsSaved) return false;

        var state = (await Sink.FindOrDefault(SharedDocument))!;
        var total = Convert.ToInt32(((IDictionary<string, object?>)state)["total"], CultureInfo.InvariantCulture);
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), context.Event, state);
        changeset.SetProperties([PropertyMappers.FromEventValueProvider("total", _ => total + 1)], ArrayIndexers.NoIndexers);
        context.AddPendingFutureSave(SharedDocument, changeset, _waitingChange);
        return false;
    });

    /// <summary>
    /// Handles an event that changes nothing this time, as when its retry finds nothing left to write.
    /// </summary>
    /// <param name="event">The event to handle.</param>
    /// <returns>Awaitable task.</returns>
    protected Task HandleWithoutWriting(AppendedEvent @event) => HandleAtWriteBoundary(@event, _ => Task.FromResult(true));

    protected async Task Flush() => Record((await _pipeline.FlushBulk()).FailedPartitions);

    protected Task<IEnumerable<FailedPartition>> EndBulk() => _pipeline.EndBulk();

    protected async Task CloseAndRetry(bool removeValidator = true)
    {
        Record(await EndBulk());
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
        var futures = Substitute.For<IProjectionFutures>();
        futures.ResolveFuture(_waitingChange).Returns(_ =>
        {
            _waitingChangeIsSaved = true;
            return Task.CompletedTask;
        });
        var save = new SaveChanges(Sink, changes, true, NullLogger<SaveChanges>.Instance, futures);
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

    // Only the first delivery meets the write boundary; the retry is handled as usual.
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

    Task HandleEveryDelivery(AppendedEvent @event, Func<ProjectionEventContext, Task<bool>> write) => Deliver(@event, async delivered =>
    {
        _atWriteBoundary = write;
        try
        {
            return await HandleInPipeline(delivered);
        }
        finally
        {
            _atWriteBoundary = null;
        }
    });

    /// <summary>
    /// A deterministic interleave between reading and saving, without a second Handle holding the same projection lock.
    /// </summary>
    sealed class AtWriteBoundary(SaveChanges save, Func<ProjectionEventContext, Task<bool>> tryWrite) : ICanPerformProjectionPipelineStep
    {
        public async ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context) =>
            await tryWrite(context) ? context : await save.Perform(projection, context);
    }
}
