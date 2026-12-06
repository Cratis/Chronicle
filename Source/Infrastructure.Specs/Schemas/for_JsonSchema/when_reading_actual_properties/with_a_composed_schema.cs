// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchema.when_reading_actual_properties;

public class with_a_composed_schema : Specification
{
    JsonSchema _schema;
    IReadOnlyDictionary<string, JsonSchemaProperty> _properties;

    void Establish() => _schema = JsonSchema.FromJson("""
        {
            "$ref": "#/$defs/base",
            "$defs": { "base": { "properties": { "inherited": { "type": "string" } } } },
            "allOf": [{ "properties": { "composed": { "type": "string" } } }],
            "properties": { "name": { "type": "string" }, "Name": { "type": "integer" } }
        }
        """);

    void Because() => _properties = _schema.ActualProperties;

    [Fact] void should_expose_only_direct_properties_in_declaration_order() => _properties.Keys.SequenceEqual(["name", "Name"]).ShouldBeTrue();
    [Fact] void should_match_names_case_sensitively() => _properties.ContainsKey("NAME").ShouldBeFalse();
}
