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
    [InlineData("""{ "anyOf": [{ "$ref": "#/definitions/id" }, { "type": "string" }] }""", Quoted)]
    [InlineData("""{ "oneOf": [{ "$ref": "#/definitions/id" }, { "type": "string" }] }""", Quoted)]
    [InlineData("""{ "type": "string" }""", Quoted)]
    void should_only_change_text_that_can_not_hold_quotes(string property, string expected)
    {
        var schema = JsonSchema.FromJson($$"""{ "type": "object", "properties": { "value": {{property}} }, "definitions": { "id": { "type": "string", "format": "guid" } } }""");

        ReleasedFormattedText.WithoutQuotes(JsonValue.Create(Quoted), schema.Properties["value"]).GetValue<string>().ShouldEqual(expected);
    }
}
