// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_whose_many_items_each_expand_defaults : given.a_generation_with_added_defaults
{
    const int Levels = 10;

    /* One item creates about 3,000 values, which is fine; a thousand items create three million. */
    static readonly JsonSchema _schema = CreateSchema();
    static readonly Dictionary<EventType, EventTypeSchema> _schemas = new() { [OrderPlaced] = new(OrderPlaced, EventTypeOwner.Client, EventTypeSource.Code, _schema) };

    AppendedEvent _single;
    AppendedEvent _many;
    AppendedEvent _filledSingle;
    AppendedEvent _filledMany;
    AppendedEvent _filledGenerations;

    void Establish()
    {
        _single = EventWithLines(1);
        _many = EventWithLines(1_000);
    }

    void Because()
    {
        _filledSingle = _defaults.Fill(_single, _schema);
        _filledMany = _defaults.Fill(_many, _schema);
        _filledGenerations = _defaults.FillGenerations(_many, _schemas);
    }

    [Fact] void should_fill_a_single_item() => Line(_filledSingle, 0).ContainsKey("left").ShouldBeTrue();
    [Fact] void should_leave_the_event_with_many_items_as_stored() => _filledMany.ShouldBeSame(_many);
    [Fact] void should_leave_the_generational_content_with_many_items_as_stored() => _filledGenerations.ShouldBeSame(_many);

    static AppendedEvent EventWithLines(int count)
    {
        const string line = """{"sku":"a"}""";
        var json = $$"""{"lines":[{{string.Join(',', Enumerable.Repeat(line, count))}}]}""";
        return EventWith(json) with { GenerationalContent = new Dictionary<int, string> { [1] = json } };
    }

    static JsonSchema CreateSchema()
    {
        var definitions = new JsonObject { [$"T{Levels}"] = JsonNode.Parse("""{"type":"object","properties":{"unit":{"type":"string","default":"each"}}}""") };
        for (var level = 0; level < Levels; level++)
        {
            definitions[$"T{level}"] = JsonNode.Parse($$$"""
                {"type":"object","properties":{
                  "left":{"$ref":"#/definitions/T{{{level + 1}}}","default":{}},
                  "right":{"$ref":"#/definitions/T{{{level + 1}}}","default":{}} } }
                """);
        }

        return JsonSchema.FromJson(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["lines"] = JsonNode.Parse("""{"type":"array","items":{"$ref":"#/definitions/T0"}}""") },
            ["definitions"] = definitions
        }.ToJsonString());
    }
}
