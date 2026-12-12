// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_property_for_property_path;

public class with_referenced_arrays : Specification
{
    const string Json = """
    {
        "type": "object",
        "definitions": {
            "Child": { "type": "object", "properties": { "key": { "type": "string", "format": "guid" } } },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
        },
        "properties": {
            "children": { "$ref": "#/definitions/Children" },
            "nodes": {
                "type": "array",
                "items": {
                    "type": "object",
                    "properties": {
                        "key": { "type": "string", "format": "guid" },
                        "children": { "$ref": "#/properties/nodes" }
                    }
                }
            },
            "loop": { "$ref": "#/properties/loop" }
        }
    }
    """;

    JsonSchema _schema;
    JsonSchemaProperty? _definitionLeaf;
    JsonSchemaProperty? _recursiveLeaf;
    JsonSchemaProperty? _recursiveDeepLeaf;
    JsonSchemaProperty? _selfReference;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        _definitionLeaf = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("children.key"));
        _recursiveLeaf = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("nodes.children.key"));
        _recursiveDeepLeaf = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("nodes.children.children.children.key"));
        _selfReference = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("loop.loop.key"));
    }

    [Fact] void should_resolve_a_property_beneath_an_array_referenced_through_definitions() => _definitionLeaf!.Format.ShouldEqual("guid");
    [Fact] void should_resolve_a_property_beneath_an_array_referenced_through_properties() => _recursiveLeaf!.Format.ShouldEqual("guid");
    [Fact] void should_resolve_a_property_beneath_a_deeply_nested_recursive_array() => _recursiveDeepLeaf!.Format.ShouldEqual("guid");
    [Fact] void should_not_resolve_a_property_beneath_a_self_reference() => _selfReference.ShouldBeNull();
}
