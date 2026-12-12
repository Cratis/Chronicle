// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_target_type_for_property_path;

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
    Type? _definitionLeaf;
    Type? _recursiveLeaf;
    Type? _selfReference;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        var typeFormats = new TypeFormats();
        _definitionLeaf = _schema.GetTargetTypeForPropertyPath(new PropertyPath("children.key"), typeFormats);
        _recursiveLeaf = _schema.GetTargetTypeForPropertyPath(new PropertyPath("nodes.children.key"), typeFormats);
        _selfReference = _schema.GetTargetTypeForPropertyPath(new PropertyPath("loop.loop.key"), typeFormats);
    }

    [Fact] void should_resolve_the_type_beneath_an_array_referenced_through_definitions() => _definitionLeaf.ShouldEqual(typeof(Guid));
    [Fact] void should_resolve_the_type_beneath_an_array_referenced_through_properties() => _recursiveLeaf.ShouldEqual(typeof(Guid));
    [Fact] void should_not_resolve_a_type_beneath_a_self_reference() => _selfReference.ShouldBeNull();
}
