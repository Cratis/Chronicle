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
    AppendedEvent _stored;

    protected const string Name = "example person";
    protected string ProtectedName { get; private set; }

    async Task Establish()
    {
        _own = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "name":{"type":"string"},
              "alias":{"type":"string","default":"example"},
              "quantity":{"type":"integer","default":17}
            }}
            """);
        var currentSchema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "name":{"type":"string"},
              "alias":{"type":"string","default":"example"},
              "quantity":{"type":"integer","default":42}
            }}
            """);
        _classified = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},
              "alias":{"type":"string","security":[{"metadataType":"EncryptedSubject","details":""}]}
            }}
            """);
        var currentType = new EventType(_type.Id, 2);
        _definition = _definition with { Generations = [new(1, _own), new(2, currentSchema), new(3, _classified)] };
        var first = new EventTypeSchema(_type, EventTypeOwner.Client, EventTypeSource.Code, _own);
        var current = new EventTypeSchema(currentType, EventTypeOwner.Client, EventTypeSource.Code, currentSchema);
        _eventTypes.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns(call =>
            new[] { first, current }.Where(schema => call.Arg<IEnumerable<EventType>>().Contains(schema.Type)).ToArray());

        var encrypted = await _manager.Apply("store", "namespace", _classified, Identifier, new JsonObject { ["name"] = Name });
        ProtectedName = encrypted["name"]!.GetValue<string>();
        var history = encrypted.ToJsonString();
        var appended = EventWith(encrypted);
        _stored = appended with
        {
            Context = appended.Context with { EventType = currentType },
            GenerationalContent = new Dictionary<int, string> { [1] = history, [2] = history },
            OriginalContent = history,
            Revisions = [new(1, appended.Context.CorrelationId, [], appended.Context.CausedBy, appended.Context.Occurred, history)]
        };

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
            new Dictionary<EventType, JoinDefinition> { [currentType] = new("joinId", new Dictionary<PropertyPath, string> { ["name"] = "name", ["quantity"] = "quantity" }, PropertyExpression.NotSet) },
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
        _projection = await factory.Create("store", "namespace", definition, readModel, [current]);
    }

    protected AppendedEvent ResolveJoin(Subject subject)
    {
        var stored = _stored with { Context = _stored.Context with { Subject = subject } };
        _eventSequence.TryGetLastEventBefore(_type.Id, "source", 2UL).Returns(Catch<Option<AppendedEvent>>.Success(new(stored)));
        var incoming = new AppendedEvent(
            EventContext.EmptyWithEventSourceId("root") with { EventType = _created, SequenceNumber = 2UL },
            new { joinId = "source" }.AsExpandoObject());
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), incoming, new());
        _projection.OnNext(new(new Key("root", ArrayIndexers.NoIndexers), incoming, changeset, ProjectionOperationType.From, false));
        return (AppendedEvent)changeset.Changes.OfType<ResolvedJoin>().Single().Source!;
    }

    protected (string? Name, int? Quantity, bool HasAlias)[] ReadPayloads(AppendedEvent joined) =>
    [
        ReadPayload(_converter.ToJsonObject(joined.Content, _own)),
        ReadPayload(JsonNode.Parse(joined.GenerationalContent[2])!.AsObject()),
        ReadPayload(JsonNode.Parse(joined.GenerationalContent[1])!.AsObject()),
        ReadPayload(JsonNode.Parse(joined.OriginalContent)!.AsObject()),
        ReadPayload(JsonNode.Parse(joined.Revisions.Single().Content)!.AsObject())
    ];

    static (string? Name, int? Quantity, bool HasAlias) ReadPayload(JsonObject payload) =>
        (payload["name"]?.GetValue<string>(), payload["quantity"]?.GetValue<int>(), payload.ContainsKey("alias"));

    void Destroy() => (_projection as IDisposable)?.Dispose();
}
