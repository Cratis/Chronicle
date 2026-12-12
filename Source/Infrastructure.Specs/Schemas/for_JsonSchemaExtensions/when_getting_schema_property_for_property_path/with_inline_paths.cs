// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_property_for_property_path;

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
    JsonSchemaProperty? _nestedObject;
    JsonSchemaProperty? _inlineArray;
    JsonSchemaProperty? _beneathNullableArray;
    JsonSchemaProperty? _beneathAllOfItem;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        _nestedObject = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("owner.address.zip"));
        _inlineArray = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("items.key"));
        _beneathNullableArray = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("maybe.number"));
        _beneathAllOfItem = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("composed.extra"));
    }

    [Fact] void should_resolve_the_property_in_a_nested_object() => _nestedObject!.Name.ShouldEqual("zip");
    [Fact] void should_resolve_the_property_in_an_inline_array_item() => _inlineArray!.Format.ShouldEqual("guid");
    [Fact] void should_not_resolve_a_property_beneath_a_nullable_array() => _beneathNullableArray.ShouldBeNull();
    [Fact] void should_resolve_a_property_beneath_an_all_of_item() => _beneathAllOfItem!.Name.ShouldEqual("extra");
}
