// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas.for_ReleasedFormattedText;

public class when_removing_quotes : Specification
{
    const string Plain = "6f0c1a52-3a3c-4c58-9d5e-0d6d1c0f7a11";
    const string Quoted = $"\"{Plain}\"";

    [Theory]
    [InlineData("""{ "type": "string", "format": "guid" }""", Plain)]
    [InlineData("""{ "type": ["string", "null"], "format": "guid?" }""", Plain)]
    [InlineData("""{ "$ref": "#/definitions/id" }""", Plain)]
    [InlineData("""{ "oneOf": [{ "type": "null" }, { "$ref": "#/definitions/id" }] }""", Plain)]
    [InlineData("""{ "anyOf": [{ "$ref": "#/definitions/id" }, { "type": "null" }] }""", Plain)]
    [InlineData("""{ "anyOf": [{ "$ref": "#/definitions/nothing" }, { "$ref": "#/definitions/id" }] }""", Plain)]
    [InlineData("""{ "$ref": "#/definitions/a1" }""", Plain)]
    [InlineData("""{ "$ref": "#/definitions/loop" }""", Quoted)]
    [InlineData("""{ "anyOf": [{ "$ref": "#/definitions/id" }, { "type": "string" }] }""", Quoted)]
    [InlineData("""{ "oneOf": [{ "$ref": "#/definitions/id" }, { "type": "string" }] }""", Quoted)]
    [InlineData("""{ "type": "string" }""", Quoted)]
    void should_only_change_text_that_can_not_hold_quotes(string property, string expected)
    {
        var schema = JsonSchema.FromJson(
            $$"""
            {
              "type": "object",
              "properties": { "value": {{property}} },
              "definitions": {
                "id": { "type": "string", "format": "guid" },
                "nothing": { "type": "null" },
                "loop": { "$ref": "#/definitions/loop" },
                "a1": { "$ref": "#/definitions/a2" },
                "a2": { "$ref": "#/definitions/a3" },
                "a3": { "$ref": "#/definitions/a4" },
                "a4": { "$ref": "#/definitions/a5" },
                "a5": { "$ref": "#/definitions/a6" },
                "a6": { "$ref": "#/definitions/a7" },
                "a7": { "$ref": "#/definitions/a8" },
                "a8": { "$ref": "#/definitions/a9" },
                "a9": { "$ref": "#/definitions/id" }
              }
            }
            """);

        ReleasedFormattedText.WithoutQuotes(JsonValue.Create(Quoted), schema.Properties["value"]).GetValue<string>().ShouldEqual(expected);
    }
}
