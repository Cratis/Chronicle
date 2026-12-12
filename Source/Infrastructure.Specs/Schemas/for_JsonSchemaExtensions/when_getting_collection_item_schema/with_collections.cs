// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaExtensions.when_getting_collection_item_schema;

public class with_collections : Specification
{
    const string Json = """
    {
        "type": "object",
        "definitions": {
            "Nothing": { "type": "null" },
            "Child": { "type": "object", "properties": { "key": { "type": "string" } } },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
        },
        "properties": {
            "referenced": { "$ref": "#/definitions/Children" },
            "optional": { "oneOf": [ { "type": "null" }, { "$ref": "#/definitions/Children" } ] },
            "inline": { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string" } } } },
            "nullableInline": { "anyOf": [ { "type": "null" }, { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string" } } } } ] },
            "inlineBesideNull": { "anyOf": [ { "$ref": "#/definitions/Nothing" }, { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string" } } } } ] },
            "name": { "type": "string" }
        }
    }
    """;

    JsonSchema _schema;

    void Establish() => _schema = JsonSchema.FromJson(Json);

    JsonSchemaProperty Property(string name) => _schema.GetFlattenedProperties().Single(_ => _.Name == name);

    [Fact] void should_get_the_item_schema_of_a_referenced_collection() => Property("referenced").GetCollectionItemSchema()!.ActualSchema.ActualProperties.Keys.ShouldContainOnly("key");
    [Fact] void should_get_the_item_schema_of_a_nullable_referenced_collection() => Property("optional").GetCollectionItemSchema()!.ActualSchema.ActualProperties.Keys.ShouldContainOnly("key");
    [Fact] void should_get_the_item_schema_of_an_inline_collection() => Property("inline").GetCollectionItemSchema()!.ActualProperties.Keys.ShouldContainOnly("key");
    [Fact] void should_not_get_an_item_schema_of_a_nullable_inline_collection() => Property("nullableInline").GetCollectionItemSchema().ShouldBeNull();
    [Fact] void should_not_get_an_item_schema_of_an_inline_collection_beside_a_reference_to_null() => Property("inlineBesideNull").GetCollectionItemSchema().ShouldBeNull();
    [Fact] void should_not_get_an_item_schema_of_a_scalar() => Property("name").GetCollectionItemSchema().ShouldBeNull();
    [Fact] void should_report_a_referenced_collection() => Property("referenced").IsReferencedCollection().ShouldBeTrue();
    [Fact] void should_report_a_nullable_referenced_collection() => Property("optional").IsReferencedCollection().ShouldBeTrue();
    [Fact] void should_not_report_an_inline_collection_as_referenced() => Property("inline").IsReferencedCollection().ShouldBeFalse();
}
