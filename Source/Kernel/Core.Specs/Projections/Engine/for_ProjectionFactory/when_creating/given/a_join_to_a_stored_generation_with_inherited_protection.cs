// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Events.for_EventCompliance.given;
using Cratis.Chronicle.Projections.Engine.Expressions;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating.given;

public class a_join_to_a_stored_generation_with_inherited_protection : a_stored_generation_with_inherited_protection
{
    static readonly EventType _created = new("created", 1);
    IProjection _projection;
    IEventSequenceStorage _eventSequence;

    async Task Establish()
    {
        _own = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "name":{"type":"string","default":"example"},
              "quantity":{"type":"integer","default":42}
            }}
            """);
        _definition = _definition with { Generations = [new(1, _own), new(2, _classified)] };
        var storedSchema = new EventTypeSchema(_type, EventTypeOwner.Client, EventTypeSource.Code, _own);
        _eventTypes.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns(new[] { storedSchema });
        await _keys.RecordErasureFor("store", "namespace", Identifier);

        _eventSequence = Substitute.For<IEventSequenceStorage>();
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore("store").EventTypes.Returns(_eventTypes);
        storage.GetEventStore("store").GetNamespace("namespace").GetEventSequence(EventSequenceId.Log).Returns(_eventSequence);
        var formats = new TypeFormats();
        var keys = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var values = new EventValueProviderExpressionResolvers(formats, NullLogger<EventValueProviderExpressionResolvers>.Instance);
        var factory = new ProjectionFactory(
            new ReadModelPropertyExpressionResolvers(values, formats, NullLogger<ReadModelPropertyExpressionResolvers>.Instance),
            values,
            new KeyExpressionResolvers(values, keys, NullLogger<KeyExpressionResolvers>.Instance),
            _converter,
            keys,
            storage,
            NullLogger<ProjectionFactory>.Instance,
            _compliance,
            schemaCache: _cache);
        var definition = new ProjectionDefinition(
            ProjectionOwner.Client,
            EventSequenceId.Log,
            "test-projection",
            "test-model",
            true,
            true,
            new(),
            new Dictionary<EventType, FromDefinition> { [_created] = new(new Dictionary<PropertyPath, string> { ["joinId"] = "joinId" }, PropertyExpression.NotSet, null) },
            new Dictionary<EventType, JoinDefinition> { [_type] = new("joinId", new Dictionary<PropertyPath, string> { ["name"] = "name", ["quantity"] = "quantity" }, PropertyExpression.NotSet) },
            new Dictionary<PropertyPath, ChildrenDefinition>(),
            [],
            new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
            new Dictionary<EventType, RemovedWithDefinition>(),
            new Dictionary<EventType, RemovedWithJoinDefinition>(),
            AutoMap: AutoMap.Disabled);
        var schema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{"joinId":{"type":"string"},"name":{"type":"string"},"quantity":{"type":"integer"}}}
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
        _projection = await factory.Create("store", "namespace", definition, readModel, [storedSchema]);
    }

    protected IDictionary<string, object?> ResolveJoin(Subject subject)
    {
        var stored = EventWith(new JsonObject());
        stored = stored with { Context = stored.Context with { Subject = subject } };
        _eventSequence.TryGetLastEventBefore(_type.Id, "source", 2UL).Returns(Catch<Option<AppendedEvent>>.Success(new(stored)));
        var incoming = new AppendedEvent(
            EventContext.EmptyWithEventSourceId("root") with { EventType = _created, SequenceNumber = 2UL },
            new { joinId = "source" }.AsExpandoObject());
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), incoming, new());
        _projection.OnNext(new(new Key("root", ArrayIndexers.NoIndexers), incoming, changeset, ProjectionOperationType.From, false));
        var resolved = (AppendedEvent)changeset.Changes.OfType<ResolvedJoin>().Single().Source!;
        return resolved.Content;
    }

    void Destroy() => (_projection as IDisposable)?.Dispose();
}
