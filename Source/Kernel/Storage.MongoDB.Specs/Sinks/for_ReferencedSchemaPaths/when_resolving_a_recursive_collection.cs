// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReferencedSchemaPaths;

public class when_resolving_a_recursive_collection : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "nodes": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "label": { "type": "string" },
                  "children": { "$ref": "#/properties/nodes" },
                  "key": { "type": "string", "format": "guid" }
                },
                "allOf": [ { "type": "object", "properties": { "extra": { "type": "string" } } } ]
              }
            }
          }
        }
        """;

    JsonSchema _schema;
    JsonSchemaProperty? _key;
    JsonSchema _item;

    async Task Establish() => _schema = await JsonSchema.FromJsonAsync(SchemaJson);

    void Because()
    {
        _key = ReferencedSchemaPaths.PropertyFor(_schema, new PropertyPath("[nodes].[children].key"), out _);
        _item = ReferencedSchemaPaths.SchemaFor(_schema, new PropertyPath("[nodes].[children]"));
    }

    [Fact] void should_resolve_the_nested_part() => _key?.Format.ShouldEqual("guid");
    [Fact] void should_keep_the_item_schema_unresolved_through_all_of() => _item.AllOf.Count.ShouldEqual(1);
}
