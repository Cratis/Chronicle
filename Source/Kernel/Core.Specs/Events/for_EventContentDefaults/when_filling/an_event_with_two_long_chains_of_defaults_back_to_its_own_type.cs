// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_with_two_long_chains_of_defaults_back_to_its_own_type : given.a_generation_with_added_defaults
{
    const int Length = 40;

    /* Following one chain back to the root and on through the other would be 80 deep, but filling stops at the repeated root. */
    static readonly JsonSchema _schema = CreateSchema();

    AppendedEvent _result;

    void Because() => _result = _defaults.Fill(EventWith("{}"), _schema);

    [Fact] void should_fill_the_first_chain_to_its_end() => DepthOf("a").ShouldEqual(Length);
    [Fact] void should_fill_the_second_chain_to_its_end() => DepthOf("b").ShouldEqual(Length);

    static JsonSchema CreateSchema()
    {
        var definitions = new JsonObject();
        foreach (var chain in new[] { "A", "B" })
        {
            for (var index = 0; index < Length; index++)
            {
                var next = index == Length - 1 ? """ "root":{"$ref":"#","default":{}} """ : $$$""" "next":{"$ref":"#/definitions/{{{chain}}}{{{index + 1}}}","default":{}} """;
                definitions[$"{chain}{index}"] = JsonNode.Parse($$$"""{"type":"object","properties":{ {{{next}}} } }""");
            }
        }

        return JsonSchema.FromJson(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = JsonNode.Parse("""{"a":{"$ref":"#/definitions/A0","default":{}},"b":{"$ref":"#/definitions/B0","default":{}}}"""),
            ["definitions"] = definitions
        }.ToJsonString());
    }

    int DepthOf(string chain)
    {
        var current = Nested(Content(_result)[chain]);
        var depth = 1;
        while (current.TryGetValue("next", out var next))
        {
            current = Nested(next);
            depth++;
        }

        return current.ContainsKey("root") ? depth : 0;
    }
}
