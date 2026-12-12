// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_schema_property_for_property_path;

public class with_referenced_arrays_in_wrappers_and_aliases : Specification
{
    const string Json = """
    {
        "type": "object",
        "definitions": {
            "Child": { "type": "object", "properties": { "key": { "type": "string", "format": "guid" } } },
            "ChildAlias": { "$ref": "#/definitions/Child" },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } },
            "AliasedChildren": { "type": "array", "items": { "$ref": "#/definitions/ChildAlias" } },
            "ChildrenAlias": { "$ref": "#/definitions/Children" },
            "Either": {
                "type": ["object", "array"],
                "properties": { "name": { "type": "string" } },
                "items": { "$ref": "#/definitions/Child" }
            }
        },
        "properties": {
            "anyOfChildren": { "anyOf": [ { "type": "null" }, { "$ref": "#/definitions/Children" } ] },
            "oneOfChildren": { "oneOf": [ { "type": "null" }, { "$ref": "#/definitions/Children" } ] },
            "aliasedArray": { "anyOf": [ { "type": "null" }, { "$ref": "#/definitions/ChildrenAlias" } ] },
            "aliased": { "$ref": "#/definitions/AliasedChildren" },
            "either": { "$ref": "#/definitions/Either" }
        }
    }
    """;

    JsonSchema _schema;
    JsonSchemaProperty? _anyOf;
    JsonSchemaProperty? _oneOf;
    JsonSchemaProperty? _aliasedArray;
    JsonSchemaProperty? _aliased;
    JsonSchemaProperty? _eitherObject;
    JsonSchemaProperty? _eitherIndexed;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        _anyOf = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("[anyOfChildren].key"));
        _oneOf = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("[oneOfChildren].key"));
        _aliasedArray = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("[aliasedArray].key"));
        _aliased = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("[aliased].key"));
        _eitherObject = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("either.name"));
        _eitherIndexed = _schema.GetSchemaPropertyForPropertyPath(new PropertyPath("[either].key"));
    }

    [Fact] void should_resolve_a_property_beneath_a_nullable_anyof_reference_to_an_array() => _anyOf!.Format.ShouldEqual("guid");
    [Fact] void should_resolve_a_property_beneath_a_nullable_oneof_reference_to_an_array() => _oneOf!.Format.ShouldEqual("guid");
    [Fact] void should_resolve_a_property_beneath_a_nullable_reference_to_an_alias_of_an_array() => _aliasedArray!.Format.ShouldEqual("guid");
    [Fact] void should_resolve_a_property_beneath_an_item_that_aliases_another_definition() => _aliased!.Format.ShouldEqual("guid");
    [Fact] void should_resolve_an_object_property_of_a_schema_that_is_object_or_array_when_not_indexed() => _eitherObject!.Type.ShouldEqual(JsonObjectType.String);
    [Fact] void should_resolve_an_item_property_of_a_schema_that_is_object_or_array_when_indexed() => _eitherIndexed!.Format.ShouldEqual("guid");
}
