// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReferencedSchemaPaths;

/// <summary>
/// A nullable collection whose null is a reference but whose items are declared inline is not a reference to an array, so it behaves as inline.
/// </summary>
public class when_resolving_an_inline_collection_beside_a_reference_to_null : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": { "Nothing": { "type": "null" } },
          "properties": {
            "children": {
              "anyOf": [
                { "$ref": "#/definitions/Nothing" },
                { "type": "array", "items": { "type": "object", "properties": { "tenant": { "type": "string", "format": "guid" } } } }
              ]
            }
          }
        }
        """;

    JsonSchema _schema;
    JsonSchemaProperty? _tenant;
    JsonSchema? _itemSchema;
    bool _throughReference;

    async Task Establish() => _schema = await JsonSchema.FromJsonAsync(SchemaJson);

    void Because()
    {
        _tenant = ReferencedSchemaPaths.PropertyFor(_schema, new PropertyPath("[children].tenant"), out _throughReference);
        _itemSchema = ReferencedSchemaPaths.ItemSchemaOf(_schema.GetFlattenedProperties().Single(_ => _.Name == "children"));
    }

    [Fact] void should_not_resolve_a_member_of_the_items() => _tenant.ShouldBeNull();
    [Fact] void should_not_report_a_reference() => _throughReference.ShouldBeFalse();
    [Fact] void should_not_resolve_an_item_schema() => _itemSchema.ShouldBeNull();
}
