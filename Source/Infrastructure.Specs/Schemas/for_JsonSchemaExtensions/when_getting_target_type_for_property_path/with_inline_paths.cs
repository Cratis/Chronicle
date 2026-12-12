// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_target_type_for_property_path;

public class with_inline_paths : Specification
{
    const string Json = """
    {
        "type": "object",
        "properties": {
            "owner": { "type": "object", "properties": { "name": { "type": "string" } } },
            "items": { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string", "format": "guid" } } } },
            "maybe": { "anyOf": [ { "type": "null" }, { "type": "array", "items": { "type": "object", "properties": { "number": { "type": "integer" } } } } ] }
        }
    }
    """;

    JsonSchema _schema;
    Type? _nestedObject;
    Type? _inlineArray;
    Type? _beneathNullableArray;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    void Because()
    {
        var typeFormats = new TypeFormats();
        _nestedObject = _schema.GetTargetTypeForPropertyPath(new PropertyPath("owner.name"), typeFormats);
        _inlineArray = _schema.GetTargetTypeForPropertyPath(new PropertyPath("items.key"), typeFormats);
        _beneathNullableArray = _schema.GetTargetTypeForPropertyPath(new PropertyPath("maybe.number"), typeFormats);
    }

    [Fact] void should_resolve_a_string_in_a_nested_object() => _nestedObject.ShouldEqual(typeof(string));
    [Fact] void should_resolve_the_format_type_in_an_inline_array_item() => _inlineArray.ShouldEqual(typeof(Guid));
    [Fact] void should_not_resolve_a_type_beneath_a_nullable_array() => _beneathNullableArray.ShouldBeNull();
}
