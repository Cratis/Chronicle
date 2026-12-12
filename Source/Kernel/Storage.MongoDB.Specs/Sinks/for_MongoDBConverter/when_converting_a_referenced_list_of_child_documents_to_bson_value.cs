// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter;

/// <summary>
/// A child collection whose schema is a reference to a definition must be stored like an inline one.
/// </summary>
public class when_converting_a_referenced_list_of_child_documents_to_bson_value : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Child": { "type": "object", "properties": {
              "id": { "type": "string" },
              "ownerId": { "type": "string", "format": "guid" }
            } },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
          },
          "properties": {
            "children": { "$ref": "#/definitions/Children" }
          }
        }
        """;

    readonly Guid _ownerId = Guid.NewGuid();
    MongoDBConverter _converter;
    ExpandoObject _child;
    BsonArray _result;

    async Task Establish()
    {
        var typeFormats = new TypeFormats();
        var schema = await JsonSchema.FromJsonAsync(SchemaJson);
        var model = new ReadModelDefinition(
            "documents",
            "documents",
            "Documents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        _converter = new(new ExpandoObjectConverter(typeFormats), typeFormats, model, NullLogger<MongoDBConverter>.Instance);
        _child = new ExpandoObject();
        var values = (IDictionary<string, object?>)_child;
        values["id"] = "first";
        values["ownerId"] = _ownerId.ToString();
    }

    void Because() => _result = _converter.ToBsonValue(new List<ExpandoObject> { _child }, new PropertyPath("children")).AsBsonArray;

    [Fact] void should_rename_the_child_id() => _result[0].AsBsonDocument.Contains("_id").ShouldBeTrue();
    [Fact] void should_type_the_child_values_by_the_schema() => _result[0]["ownerId"].BsonType.ShouldNotEqual(BsonType.String);
}
