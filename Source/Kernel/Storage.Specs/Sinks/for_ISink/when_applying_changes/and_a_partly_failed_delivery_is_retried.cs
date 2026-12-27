// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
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
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes;

/// <summary>
/// A sink does not recognize a repeated event of a projection with children, so the retry has to start after the last handled event.
/// </summary>
/// <typeparam name="THarness">The harness supplying the implementation under specification.</typeparam>
public abstract class and_a_partly_failed_delivery_is_retried<THarness> : Specification
    where THarness : ISinkHarness, new()
{
    const string SchemaJson = """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "notes":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"edits":{"type":"integer","format":"int32"}}}}
        }}
        """;

    static readonly EventType _noteEdited = new("NoteEdited", 1);

    THarness _harness;
    ISink _sink;
    IProjection _projection;
    ProjectionPipeline _pipeline;
    AppendedEvent[] _events;
    IDictionary<string, object?>[] _notes;

    async Task Establish()
    {
        _harness = CreateHarness();
        var readModel = new ReadModelDefinition(
            "retried_roots",
            "retried_roots",
            "Retried roots",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(SchemaJson) },
            []);
        _sink = _harness.CreateSink(readModel);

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
        ICanPerformProjectionPipelineStep[] steps =
        [
            new ResolveKey(sequence, _sink, formats, NullLogger<ResolveKey>.Instance),
            new SetInitialState(_sink, NullLogger<SetInitialState>.Instance),
            new HandleEvent(sequence, _sink, NullLogger<HandleEvent>.Instance),
            new FailOnceAt(3UL),
            new SaveChanges(_sink, changes, true, NullLogger<SaveChanges>.Instance)
        ];
        _pipeline = new(_projection, _sink, changes, new ObjectComparer(), steps, new ProjectionHandleLock(), Substitute.For<IReplayScopedCache>(), NullLogger<ProjectionPipeline>.Instance, () => Task.CompletedTask);
        _events = [EventAt(1UL), EventAt(2UL), EventAt(3UL)];
    }

    async Task Because()
    {
        var lastHandled = await DeliverUntilFailure(_events);
        await DeliverUntilFailure(_events.Where(_ => _.Context.SequenceNumber > lastHandled));
        var state = (IDictionary<string, object?>)(await _sink.FindOrDefault(new Key("root", ArrayIndexers.NoIndexers)))!;
        _notes = ((IEnumerable<object>)state["notes"]!).Cast<IDictionary<string, object?>>().ToArray();
    }

    void Destroy()
    {
        (_projection as IDisposable)?.Dispose();
        _harness.Dispose();
    }

    [Fact] public void should_count_every_event_once() => Convert.ToInt32(_notes[0]["edits"], CultureInfo.InvariantCulture).ShouldEqual(3);
    [Fact] public void should_store_the_child_once() => _notes.Select(_ => _["id"]).ShouldEqual<IEnumerable<object?>>(["note-1"]);

    /// <summary>
    /// Creates the harness supplying the implementation under specification.
    /// </summary>
    /// <returns>The harness to run the contract through.</returns>
    protected virtual THarness CreateHarness() => new();

    static ProjectionDefinition DefinitionFor(ReadModelDefinition readModel) => new(
        ProjectionOwner.Client,
        EventSequenceId.Log,
        "retried",
        readModel.Identifier,
        true,
        true,
        new(),
        new Dictionary<EventType, FromDefinition>(),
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

    static AppendedEvent EventAt(EventSequenceNumber sequenceNumber)
    {
        dynamic content = new ExpandoObject();
        content.id = "note-1";
        return new(EventContext.EmptyWithEventSourceId("root") with { EventType = _noteEdited, SequenceNumber = sequenceNumber }, content);
    }

    async Task<EventSequenceNumber> DeliverUntilFailure(IEnumerable<AppendedEvent> events)
    {
        var lastHandled = EventSequenceNumber.Unavailable;
        foreach (var @event in events)
        {
            try
            {
                await _pipeline.Handle(@event);
            }
            catch (InvalidOperationException)
            {
                break;
            }

            lastHandled = @event.Context.SequenceNumber;
        }

        return lastHandled;
    }

    sealed class FailOnceAt(EventSequenceNumber sequenceNumber) : ICanPerformProjectionPipelineStep
    {
        bool _failed;

        /// <inheritdoc/>
        public ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context)
        {
            if (_failed || context.Event.Context.SequenceNumber != sequenceNumber)
            {
                return ValueTask.FromResult(context);
            }

            _failed = true;
            throw new InvalidOperationException("boom");
        }
    }
}
