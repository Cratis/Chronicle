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
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_handling_events_of_a_variant_with_children.given;

/// <summary>
/// A card that is one variant of a group, with labels and tasks as children, running the real factory, pipeline steps,
/// event log and sink in memory.
/// </summary>
public class a_card_that_is_a_variant : for_ProjectionFactory.when_creating.given.a_child_collection_projection
{
    protected const string Card = "card";

    static readonly EventType _entered = new("CardEntered", EventTypeGeneration.First);
    static readonly EventType _left = new("CardLeft", EventTypeGeneration.First);
    static readonly EventType _labelled = new("CardLabelled", EventTypeGeneration.First);
    static readonly EventType _unlabelled = new("CardUnlabelled", EventTypeGeneration.First);
    static readonly EventType _taskAdded = new("CardTaskAdded", EventTypeGeneration.First);
    static readonly EventType _taskStarted = new("CardTaskStarted", EventTypeGeneration.First);

    EventSequenceStorage _eventLog;
    InMemorySink _sink;
    IProjection _projection;
    ProjectionPipeline _pipeline;
    ulong _nextSequenceNumber;

    async Task Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "id":{"type":"string"},
              "title":{"type":"string"},
              "labels":{"type":"array","items":{"type":"object","properties":{"name":{"type":"string"}}}},
              "tasks":{"type":"array","items":{"type":"object","properties":{
                "id":{"type":"string"},
                "text":{"type":"string"},
                "state":{"type":"string"}}}}
            }}
            """);

        var labels = Child() with
        {
            IdentifiedBy = "name",
            From = new Dictionary<EventType, FromDefinition>
            {
                [_labelled] = new(new Dictionary<PropertyPath, string>(), "label", WellKnownExpressions.EventSourceId)
            },
            RemovedWith = new Dictionary<EventType, RemovedWithDefinition>
            {
                [_unlabelled] = new("label", WellKnownExpressions.EventSourceId)
            }
        };
        var tasks = Child() with
        {
            IdentifiedBy = "id",
            From = new Dictionary<EventType, FromDefinition>
            {
                [_taskAdded] = new(new Dictionary<PropertyPath, string> { ["text"] = "text" }, "task", WellKnownExpressions.EventSourceId)
            },
            Join = new Dictionary<EventType, JoinDefinition>
            {
                [_taskStarted] = new("id", new Dictionary<PropertyPath, string> { ["state"] = "state" }, PropertyExpression.NotSet)
            }
        };
        _definition = _definition with
        {
            IsVariant = true,
            From = new Dictionary<EventType, FromDefinition>
            {
                [_entered] = new(new Dictionary<PropertyPath, string> { ["title"] = "title" }, WellKnownExpressions.EventSourceId, null)
            },
            RemovedWith = new Dictionary<EventType, RemovedWithDefinition>
            {
                [_left] = new(WellKnownExpressions.EventSourceId, WellKnownExpressions.EventSourceId)
            },
            Children = new Dictionary<PropertyPath, ChildrenDefinition> { ["labels"] = labels, ["tasks"] = tasks }
        };

        _eventLog = new EventSequenceStorage(_eventStore, _namespace, EventSequenceId.Log, Substitute.For<IIdentityStorage>());
        _eventSequenceStorage
            .TryGetLastEventBefore(Arg.Any<EventTypeId>(), Arg.Any<EventSourceId>(), Arg.Any<EventSequenceNumber>())
            .Returns(call => _eventLog.TryGetLastEventBefore(call.ArgAt<EventTypeId>(0), call.ArgAt<EventSourceId>(1), call.ArgAt<EventSequenceNumber>(2)));

        var formats = new TypeFormats();
        _sink = new InMemorySink(_readModel, formats);
        _projection = await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
        _pipeline = new ProjectionPipeline(
            _projection,
            _sink,
            Substitute.For<IChangesetStorage>(),
            new ObjectComparer(),
            [
                new ResolveKey(_eventLog, _sink, formats, NullLogger<ResolveKey>.Instance),
                new SetInitialState(_sink, NullLogger<SetInitialState>.Instance),
                new HandleEvent(_eventLog, _sink, NullLogger<HandleEvent>.Instance),
                new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance)
            ],
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            () => Task.CompletedTask,
            history: _eventLog);
    }

    void Destroy()
    {
        (_projection as IDisposable)?.Dispose();
        _sink.Dispose();
    }

    protected Task Entered(string title) => Project(Card, _entered, new { title });

    protected Task Left() => Project(Card, _left, new { });

    protected Task Labelled(string label) => Project(Card, _labelled, new { label });

    protected Task Unlabelled(string label) => Project(Card, _unlabelled, new { label });

    protected Task TaskAdded(string task, string text) => Project(Card, _taskAdded, new { task, text });

    protected Task TaskStarted(string task, string state) => Project(task, _taskStarted, new { state });

    protected bool IsStored => _sink.Collection.ContainsKey(Card);

    protected IDictionary<string, object?> StoredCard => _sink.Collection[Card];

    protected IEnumerable<string> StoredLabels => Children("labels").Select(label => (string)label["name"]!);

    protected IEnumerable<IDictionary<string, object?>> StoredTasks => Children("tasks");

    IEnumerable<IDictionary<string, object?>> Children(string property) =>
        StoredCard.TryGetValue(property, out var children) && children is IEnumerable<object> items
            ? items.Cast<IDictionary<string, object?>>()
            : [];

    async Task Project(EventSourceId eventSourceId, EventType eventType, object content)
    {
        var sequenceNumber = _nextSequenceNumber++;
        await _eventLog.Append(
            sequenceNumber,
            EventSourceType.Default,
            eventSourceId,
            EventStreamType.All,
            EventStreamId.Default,
            eventType,
            CorrelationId.New(),
            [],
            [],
            [],
            DateTimeOffset.UnixEpoch.AddSeconds(sequenceNumber),
            new Dictionary<EventTypeGeneration, ExpandoObject> { [EventTypeGeneration.First] = content.AsExpandoObject() },
            new Dictionary<EventTypeGeneration, EventHash>());
        await _pipeline.Handle(_eventLog.Events.Single(_ => _.Context.SequenceNumber == sequenceNumber));
    }
}
