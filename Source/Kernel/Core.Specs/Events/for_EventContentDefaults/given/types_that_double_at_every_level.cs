// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.given;

public class types_that_double_at_every_level : a_generation_with_added_defaults
{
    protected const int Levels = 40;

    /* Every type refers to the next one twice, so there are 40 types but 2^40 routes to the last one. */
    protected static JsonSchema SchemaWithReference(string attributes, string second = "right")
    {
        var definitions = new JsonObject
        {
            [$"T{Levels}"] = JsonNode.Parse("""{"type":"object","properties":{"unit":{"type":"string","default":"each"}}}""")
        };
        for (var level = 0; level < Levels; level++)
        {
            definitions[$"T{level}"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject { ["left"] = ReferenceTo(level + 1, attributes), [second] = ReferenceTo(level + 1, attributes) }
            };
        }

        return JsonSchema.FromJson(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["first"] = ReferenceTo(0, attributes) },
            ["definitions"] = definitions
        }.ToJsonString());
    }

    static JsonNode ReferenceTo(int level, string attributes)
    {
        var reference = JsonNode.Parse(attributes)!.AsObject();
        reference["$ref"] = $"#/definitions/T{level}";
        return reference;
    }
}
