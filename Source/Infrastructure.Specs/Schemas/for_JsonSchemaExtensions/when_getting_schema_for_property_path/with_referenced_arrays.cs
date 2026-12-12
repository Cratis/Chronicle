// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_for_property_path;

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
    JsonSchema _definitionItem;
    JsonSchema _definitionLeaf;
    JsonSchema _recursiveItem;
    JsonSchema _recursiveDeepItem;
    JsonSchema _selfReference;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        _definitionItem = _schema.GetSchemaForPropertyPath(new PropertyPath("children"));
        _definitionLeaf = _schema.GetSchemaForPropertyPath(new PropertyPath("children.key"));
        _recursiveItem = _schema.GetSchemaForPropertyPath(new PropertyPath("nodes.children"));
        _recursiveDeepItem = _schema.GetSchemaForPropertyPath(new PropertyPath("nodes.children.children.children"));
        _selfReference = _schema.GetSchemaForPropertyPath(new PropertyPath("loop.loop"));
    }

    [Fact] void should_resolve_the_item_schema_of_an_array_referenced_through_definitions() => _definitionItem.ActualProperties.Keys.ShouldContainOnly("key");
    [Fact] void should_resolve_a_leaf_beneath_an_array_referenced_through_definitions() => _definitionLeaf.Type.ShouldEqual(JsonObjectType.String);
    [Fact] void should_resolve_the_item_schema_of_an_array_referenced_through_properties() => _recursiveItem.ActualProperties.Keys.ShouldContainOnly("key", "children");
    [Fact] void should_resolve_a_deeply_nested_recursive_item_schema() => _recursiveDeepItem.ActualProperties.Keys.ShouldContainOnly("key", "children");
    [Fact] void should_resolve_a_self_reference_without_looping() => _selfReference.ShouldNotBeNull();
}
