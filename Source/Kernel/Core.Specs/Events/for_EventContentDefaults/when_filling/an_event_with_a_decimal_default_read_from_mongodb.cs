// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;
using EventType = Cratis.Chronicle.Concepts.Events.EventType;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_with_a_decimal_default_read_from_mongodb : given.a_generation_with_added_defaults
{
    const string Declared = """{"type":"object","properties":{"name":{"type":"string"},"rate":{"type":"number","format":"decimal","default":0.1}}}""";

    JsonSchema _schema;
    AppendedEvent _filled;
    AppendedEvent _filledGenerations;

    void Establish() => _schema = new EventTypeDefinition(OrderPlaced.Id, EventTypeOwner.Client, false, [new(1, JsonSchema.FromJson(Declared))], [])
        .ToMongoDB().ToDefinition().Generations.Single().Schema;

    void Because()
    {
        _filled = _defaults.Fill(EventWith("""{"name":"order"}"""), _schema);
        _filledGenerations = _defaults.FillGenerations(
            EventWith("""{"name":"order"}""") with { GenerationalContent = new Dictionary<int, string> { [1] = """{"name":"order"}""" } },
            new Dictionary<EventType, EventTypeSchema> { [OrderPlaced] = new(OrderPlaced, EventTypeOwner.Client, EventTypeSource.Code, _schema) });
    }

    [Fact] void should_fill_the_content_with_the_declared_value() => Content(_filled)["rate"].ShouldEqual(0.1m);
    [Fact] void should_fill_the_generational_content_with_the_declared_value() => JsonNode.Parse(_filledGenerations.GenerationalContent[1])!["rate"]!.ToJsonString().ShouldEqual("0.1");
}
