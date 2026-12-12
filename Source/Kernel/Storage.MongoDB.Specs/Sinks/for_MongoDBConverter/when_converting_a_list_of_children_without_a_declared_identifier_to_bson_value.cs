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
/// A child carrying an id its item schema does not declare keeps it as id: reading only renames _id back when the
/// schema declares an identifier, so converting would change the field readers get back.
/// </summary>
public class when_converting_a_list_of_children_without_a_declared_identifier_to_bson_value : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "children": { "type": "array", "items": { "type": "object", "properties": {
              "ownerId": { "type": "string", "format": "guid" }
            } } }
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

    [Fact] void should_store_the_child_as_is() => _result[0].ShouldEqual(_child.ToBsonValue());
}
