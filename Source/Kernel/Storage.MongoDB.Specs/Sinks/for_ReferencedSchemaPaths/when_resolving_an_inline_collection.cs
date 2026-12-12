// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReferencedSchemaPaths;

public class when_resolving_an_inline_collection : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "children": {
              "type": "array",
              "items": { "type": "object", "properties": { "key": { "type": "object", "properties": { "tenant": { "type": "string", "format": "guid" } } } } }
            },
            "name": { "type": "string" }
          }
        }
        """;

    JsonSchema _schema;
    JsonSchemaProperty? _property;
    JsonSchemaProperty? _expectedProperty;
    JsonSchema _collectionSchema;
    bool _throughReference;

    async Task Establish() => _schema = await JsonSchema.FromJsonAsync(SchemaJson);

    void Because()
    {
        var path = new PropertyPath("[children].key.tenant");
        _property = ReferencedSchemaPaths.PropertyFor(_schema, path, out _throughReference);
        _expectedProperty = _schema.GetSchemaPropertyForPropertyPath(path);
        _collectionSchema = ReferencedSchemaPaths.SchemaFor(_schema, new PropertyPath("[children]"));
    }

    [Fact] void should_resolve_the_same_property_as_the_shared_helper() => ReferenceEquals(_property, _expectedProperty).ShouldBeTrue();
    [Fact] void should_not_report_a_reference() => _throughReference.ShouldBeFalse();
    [Fact] void should_resolve_the_collection_to_the_same_schema_as_the_shared_helper() => ReferenceEquals(_collectionSchema, _schema.GetSchemaForPropertyPath(new PropertyPath("[children]"))).ShouldBeTrue();
}
