// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_property_for_property_path;

public class with_allof_in_distinct_resources_with_identical_content : Specification
{
    const string Json = """
    {
        "$id": "https://example.com/a/",
        "type": "object",
        "$defs": {
            "X": { "allOf": [ { "$ref": "next/#/$defs/S" } ] },
            "Next": {
                "$id": "next/",
                "$defs": {
                    "S": { "allOf": [ { "$ref": "next/#/$defs/S" } ] },
                    "Inner": {
                        "$id": "next/",
                        "$defs": {
                            "S": { "type": "object", "properties": { "deep": { "type": "string", "format": "guid" } } }
                        }
                    }
                }
            }
        },
        "properties": {
            "p": { "$ref": "#/$defs/X" }
        }
    }
    """;

    JsonSchemaProperty? _result;

    void Because() => _result = JsonSchema.FromJson(Json).GetSchemaPropertyForPropertyPath(new PropertyPath("p.deep"));

    [Fact] void should_find_the_property_declared_in_the_deeper_resource() => _result!.Format.ShouldEqual("guid");
}
