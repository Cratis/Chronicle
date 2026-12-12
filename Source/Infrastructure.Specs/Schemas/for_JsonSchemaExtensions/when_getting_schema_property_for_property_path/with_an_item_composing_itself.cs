// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_property_for_property_path;

public class with_an_item_composing_itself : Specification
{
    const string Json = """
    {
        "type": "object",
        "definitions": {
            "Child": {
                "type": "object",
                "properties": { "key": { "type": "string", "format": "guid" } },
                "allOf": [ { "$ref": "#/definitions/Child" } ]
            },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
        },
        "properties": {
            "children": { "$ref": "#/definitions/Children" }
        }
    }
    """;

    JsonSchemaProperty? _result;

    void Because() => _result = JsonSchema.FromJson(Json).GetSchemaPropertyForPropertyPath(new PropertyPath("children.key"));

    [Fact] void should_resolve_the_property_without_overflowing_the_stack() => _result!.Format.ShouldEqual("guid");
}
