// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Expressions;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.given;

public class deferred_child_events : Specification
{
    protected static readonly EventType _childAdded = "ChildAddedToRoot";
    protected static readonly EventType _emailChanged = "ChildEmailChanged";
    protected static readonly EventType _childRemoved = "ChildRemovedFromRoot";
    protected static readonly EventType _rootCreated = "RootCreated";
    protected IProjection _projection;
    protected InMemorySink _sink;
    protected IProjectionFuturesStore _futures;
    protected ResolveFutures _resolve;
    protected SaveChanges _save;
    readonly List<DeferredChildRun> _runs = [];
    DeferredChildRun _run;

    protected virtual PropertyPath ChildrenPath => "children";

    protected virtual PropertyExpression ChildKey => "id";

    protected virtual IReadOnlyDictionary<PropertyPath, string> ChildAddedProperties =>
        new Dictionary<PropertyPath, string> { ["name"] = "name", ["email"] = "email" };

    protected virtual FromEveryDefinition RootEveryEvent => new(new Dictionary<PropertyPath, string>(), false);

    async Task Establish()
    {
        _futures = new PartitionRebuildFutures();
        _run = await CreateRun(ChildrenPath, _futures);
        _projection = _run.Projection;
        _sink = _run.Sink;
        _resolve = _run.Resolve;
        _save = _run.Save;
    }

    void Destroy()
    {
        foreach (var run in _runs)
        {
            run.Sink.Dispose();
        }
    }

    protected async Task<DeferredChildRun> CreateRun(
        PropertyPath childrenPath,
        IProjectionFuturesStore futures,
        IClusterReleases? releases = null,
        IEventGenerationRelease? eventRelease = null)
    {
        EventStoreName eventStore = "event-store";
        EventStoreNamespaceName @namespace = "namespace";
        var sequence = new EventSequenceStorage(eventStore, @namespace, EventSequenceId.Log, Substitute.For<IIdentityStorage>());
        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        storage.GetEventStore(eventStore).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(@namespace).Returns(namespaceStorage);
        namespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(sequence);

        var formats = new TypeFormats();
        var keyResolvers = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var values = new EventValueProviderExpressionResolvers(formats, NullLogger<EventValueProviderExpressionResolvers>.Instance);
        var factory = new ProjectionFactory(
            new ReadModelPropertyExpressionResolvers(values, formats, NullLogger<ReadModelPropertyExpressionResolvers>.Instance),
            values,
            new KeyExpressionResolvers(values, keyResolvers, NullLogger<KeyExpressionResolvers>.Instance),
            new ExpandoObjectConverter(formats),
            keyResolvers,
            storage,
            NullLogger<ProjectionFactory>.Instance,
            eventGenerationRelease: eventRelease);
        var schema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "id":{"type":"string"},"name":{"type":"string"},"count":{"type":"integer","format":"int64"},
              "children":{"type":"array","items":{"type":"object","properties":{
                "id":{"type":"string"},"name":{"type":"string"},"email":{"type":"string"},"amount":{"type":"number","format":"decimal"}
              }}},
              "items":{"type":"array","items":{"type":"object","properties":{
                "id":{"type":"string"},"name":{"type":"string"},"email":{"type":"string"}
              }}}
            }}
            """);
        var readModel = new ReadModelDefinition(
            "test-model",
            "test-model",
            "test-model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        var definition = Definition(childrenPath);
        EventTypeSchema[] eventTypeSchemas = [];
        if (eventRelease is not null)
        {
            definition = definition with { GenerationDelivery = EventGenerationDelivery.Pinned };
            eventTypeSchemas = [.. new[] { _childAdded, _emailChanged, _childRemoved, _rootCreated }.Select(type => new EventTypeSchema(type, EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema()))];
        }

        var projection = await factory.Create(eventStore, @namespace, definition, readModel, eventTypeSchemas);
        var sink = new InMemorySink(readModel, formats);
        var tracker = new ProjectionFuturesTracker();
        var resolve = new ResolveFutures(
            tracker,
            futures,
            formats,
            new ObjectComparer(),
            Substitute.For<ICanProtectFutureChangesets>(),
            NullLogger<ResolveFutures>.Instance,
            sequence,
            sink);
        var save = new SaveChanges(futures, sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance);
        ICanPerformProjectionPipelineStep[] beforeResolve =
        [
            new ResolveKey(sequence, sink, formats, NullLogger<ResolveKey>.Instance),
            new SetInitialState(sink, NullLogger<SetInitialState>.Instance),
            new HandleEvent(sequence, sink, NullLogger<HandleEvent>.Instance),
            new StoreFutures(tracker, futures, NullLogger<StoreFutures>.Instance) { ClusterReleases = releases }
        ];
        var run = new DeferredChildRun(projection, sequence, sink, resolve, save, beforeResolve, childrenPath);
        _runs.Add(run);
        return run;
    }

    protected static AppendedEvent Event(EventType type, ulong sequence, object content) => new(
        EventContext.EmptyWithEventSourceId("root") with { EventType = type, SequenceNumber = sequence },
        content.AsExpandoObject());

    protected static async Task Append(DeferredChildRun run, AppendedEvent @event)
    {
        var context = @event.Context;
        var result = await run.EventLog.AppendMany(
        [
            new EventToAppendToStorage(context.SequenceNumber, EventSourceType.Default, context.EventSourceId, EventStreamType.All, EventStreamId.Default, context.EventType, CorrelationId.New(), [], [], [], DateTimeOffset.UnixEpoch, @event.Content, EventHash.NotSet)
        ]);
        result.TryGetResult(out _).ShouldBeTrue();
    }

    protected Task<ProjectionEventContext> Process(AppendedEvent incoming, bool save = true) => _run.Process(incoming, save);

    protected Task<IDictionary<string, object?>[]> StoredChildren(Key key) => _run.StoredChildren(key, ChildrenPath);

    ProjectionDefinition Definition(PropertyPath childrenPath)
    {
        var children = new ChildrenDefinition(
            (PropertyPath)"id",
            new Dictionary<EventType, FromDefinition>
            {
                [_childAdded] = new(ChildAddedProperties, ChildKey, WellKnownExpressions.EventSourceId),
                [_emailChanged] = new(new Dictionary<PropertyPath, string> { ["email"] = "email" }, ChildKey, WellKnownExpressions.EventSourceId)
            },
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition>(),
            new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
            new Dictionary<EventType, RemovedWithDefinition> { [_childRemoved] = new(ChildKey, WellKnownExpressions.EventSourceId) },
            new Dictionary<EventType, RemovedWithJoinDefinition>(),
            AutoMap: AutoMap.Disabled);
        return new ProjectionDefinition(
            ProjectionOwner.Client,
            EventSequenceId.Log,
            "test-projection",
            "test-model",
            true,
            true,
            new(),
            new Dictionary<EventType, FromDefinition>
            {
                [_rootCreated] = new(new Dictionary<PropertyPath, string> { ["name"] = "name" }, PropertyExpression.NotSet, null)
            },
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition> { [childrenPath] = children },
            [],
            RootEveryEvent,
            new Dictionary<EventType, RemovedWithDefinition>(),
            new Dictionary<EventType, RemovedWithJoinDefinition>(),
            AutoMap: AutoMap.Disabled);
    }

    protected sealed class DeferredChildRun(
        IProjection projection,
        EventSequenceStorage eventLog,
        InMemorySink sink,
        ResolveFutures resolve,
        SaveChanges save,
        ICanPerformProjectionPipelineStep[] beforeResolve,
        PropertyPath childrenPath)
    {
        public IProjection Projection { get; } = projection;

        public EventSequenceStorage EventLog { get; } = eventLog;

        public InMemorySink Sink { get; } = sink;

        public ResolveFutures Resolve { get; } = resolve;

        public SaveChanges Save { get; } = save;

        public async Task<ProjectionEventContext> Process(AppendedEvent incoming, bool save = true)
        {
            var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), incoming, new ExpandoObject());
            var context = new ProjectionEventContext(Key.Undefined, incoming, changeset, Projection.GetOperationTypeFor(incoming.Context.EventType), false);
            foreach (var step in beforeResolve)
            {
                context = await step.Perform(Projection, context);
            }
            context = await Resolve.Perform(Projection, context);
            if (save)
            {
                context = await Save.Perform(Projection, context);
            }
            return context;
        }

        public Task<IDictionary<string, object?>[]> StoredChildren(Key key) => StoredChildren(key, childrenPath);

        public async Task<IDictionary<string, object?>[]> StoredChildren(Key key, PropertyPath path)
        {
            var state = (IDictionary<string, object?>)(await Sink.FindOrDefault(key))!;
            return state.TryGetValue(path.Path, out var children) && children is IEnumerable<object> items
                ? items.Cast<IDictionary<string, object?>>().ToArray()
                : [];
        }
    }
}
