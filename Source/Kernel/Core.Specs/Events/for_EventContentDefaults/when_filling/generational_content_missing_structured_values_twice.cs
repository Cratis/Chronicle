// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class generational_content_missing_structured_values_twice : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object","properties":{
          "address":{"type":"object","default":{},"properties":{"country":{"type":"string","default":"NO"}}},
          "lines":{"type":"array","default":[{}],"items":{"type":"object","properties":{"unit":{"type":"string","default":"each"}}}}
        }}
        """);
    static readonly Dictionary<EventType, EventTypeSchema> _schemas = new() { [OrderPlaced] = new(OrderPlaced, EventTypeOwner.Client, EventTypeSource.Code, _schema) };

    AppendedEvent _filled;
    AppendedEvent _result;
    JsonObject Generation => JsonNode.Parse(_filled.GenerationalContent[1])!.AsObject();

    void Establish() => _filled = _defaults.FillGenerations(
        EventWith("{}") with { GenerationalContent = new Dictionary<int, string> { [1] = "{}" } },
        _schemas);

    void Because() => _result = _defaults.FillGenerations(_filled, _schemas);

    [Fact] void should_fill_children_of_a_default_object_on_the_first_pass() => Generation["address"]!["country"]!.GetValue<string>().ShouldEqual("NO");
    [Fact] void should_fill_children_of_a_default_array_on_the_first_pass() => Generation["lines"]![0]!["unit"]!.GetValue<string>().ShouldEqual("each");
    [Fact] void should_not_change_the_content_on_the_second_pass() => _result.ShouldBeSame(_filled);
}
