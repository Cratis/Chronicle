// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReferencedSchemaPaths;

/// <summary>
/// A nullable collection that declares its items inline is not a reference, so it resolves the way it always has.
/// </summary>
public class when_resolving_a_nullable_inline_collection : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "children": {
              "anyOf": [
                { "type": "null" },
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
