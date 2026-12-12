// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_for_property_path;

public class with_inline_paths : Specification
{
    const string Json = """
    {
        "type": "object",
        "definitions": {
            "Base": { "type": "object", "properties": { "baseId": { "type": "string" } } }
        },
        "properties": {
            "owner": { "type": "object", "properties": { "address": { "type": "object", "properties": { "zip": { "type": "string" } } } } },
            "items": { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string", "format": "guid" } } } },
            "maybe": { "anyOf": [ { "type": "null" }, { "type": "array", "items": { "type": "object", "properties": { "number": { "type": "integer" } } } } ] },
            "composed": { "type": "array", "items": { "allOf": [ { "$ref": "#/definitions/Base" }, { "type": "object", "properties": { "extra": { "type": "string" } } } ] } }
        }
    }
    """;

    JsonSchema _schema;
    JsonSchema _nestedObject;
    JsonSchema _inlineArray;
    JsonSchema _inlineArrayLeaf;
    JsonSchema _nullableArray;
    JsonSchema _allOfItem;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        _nestedObject = _schema.GetSchemaForPropertyPath(new PropertyPath("owner.address"));
        _inlineArray = _schema.GetSchemaForPropertyPath(new PropertyPath("items"));
        _inlineArrayLeaf = _schema.GetSchemaForPropertyPath(new PropertyPath("items.key"));
        _nullableArray = _schema.GetSchemaForPropertyPath(new PropertyPath("maybe"));
        _allOfItem = _schema.GetSchemaForPropertyPath(new PropertyPath("composed"));
    }

    [Fact] void should_resolve_the_nested_object() => _nestedObject.ActualProperties.Keys.ShouldContainOnly("zip");
    [Fact] void should_resolve_the_item_schema_of_an_inline_array() => _inlineArray.ActualProperties.Keys.ShouldContainOnly("key");
    [Fact] void should_resolve_a_leaf_beneath_an_inline_array_to_the_leaf_type() => _inlineArrayLeaf.Type.ShouldEqual(JsonObjectType.String);
    [Fact] void should_resolve_a_nullable_array_to_the_array_schema() => _nullableArray.Type.HasFlag(JsonObjectType.Array).ShouldBeTrue();
    [Fact] void should_keep_the_all_of_item_uncollapsed() => _allOfItem.AllOf.Count.ShouldEqual(2);
}
