// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReferencedSchemaPaths;

public class when_resolving_a_referenced_collection : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Child": { "type": "object", "properties": {
              "key": { "type": "object", "properties": { "id": { "type": "string" }, "tenant": { "type": "string", "format": "guid" } } },
              "name": { "type": "string" }
            } },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
          },
          "properties": {
            "children": { "$ref": "#/definitions/Children" },
            "optional": { "anyOf": [ { "type": "null" }, { "$ref": "#/definitions/Children" } ] }
          }
        }
        """;

    JsonSchema _schema;
    JsonSchemaProperty? _tenant;
    JsonSchemaProperty? _optionalTenant;
    bool _throughReference;
    bool _optionalThroughReference;
    JsonSchema _itemSchema;

    async Task Establish() => _schema = await JsonSchema.FromJsonAsync(SchemaJson);

    void Because()
    {
        _tenant = ReferencedSchemaPaths.PropertyFor(_schema, new PropertyPath("[children].key.tenant"), out _throughReference);
        _optionalTenant = ReferencedSchemaPaths.PropertyFor(_schema, new PropertyPath("[optional].key.tenant"), out _optionalThroughReference);
        _itemSchema = ReferencedSchemaPaths.SchemaFor(_schema, new PropertyPath("[children]"));
    }

    [Fact] void should_resolve_the_part_through_the_item_schema() => _tenant?.Format.ShouldEqual("guid");
    [Fact] void should_report_that_it_went_through_a_reference() => _throughReference.ShouldBeTrue();
    [Fact] void should_resolve_a_nullable_referenced_collection() => _optionalTenant?.Format.ShouldEqual("guid");
    [Fact] void should_report_that_the_nullable_one_went_through_a_reference() => _optionalThroughReference.ShouldBeTrue();
    [Fact] void should_resolve_the_collection_to_its_item_schema() => _itemSchema.GetFlattenedProperties().Select(_ => _.Name).ShouldContainOnly("key", "name");
}
