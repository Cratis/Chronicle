// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter.when_getting_the_stored_child_identifier.given;

public class a_converter_with_a_composite_child_key_schema : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "children": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "key": {
                    "type": "object",
                    "properties": {
                      "id": { "type": "string" },
                      "tenant": { "type": "string", "format": "guid" }
                    }
                  }
                }
              }
            }
          }
        }
        """;

    protected readonly PropertyPath _identifierPath = new("[children].key");
    protected MongoDBConverter _converter;
    protected ExpandoObjectConverter _expandoObjectConverter;
    protected JsonSchema _itemSchema;
    protected ILogger<MongoDBConverter> _logger;

    async Task Establish()
    {
        var schema = await JsonSchema.FromJsonAsync(SchemaJson);
        var readModel = new ReadModelDefinition(
            "parents",
            "parents",
            "Parents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        var typeFormats = new TypeFormats();
        _expandoObjectConverter = new ExpandoObjectConverter(typeFormats);
        _logger = Substitute.For<ILogger<MongoDBConverter>>();
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _itemSchema = schema.Properties["children"].Item!;
        _converter = new MongoDBConverter(_expandoObjectConverter, typeFormats, readModel, _logger);
    }
}
