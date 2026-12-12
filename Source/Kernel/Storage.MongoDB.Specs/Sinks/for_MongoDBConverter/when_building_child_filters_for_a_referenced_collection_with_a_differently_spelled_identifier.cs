// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter;

/// <summary>
/// The identifier is converted by the schema property it names, whatever case the caller spelled it in.
/// </summary>
public class when_building_child_filters_for_a_referenced_collection_with_a_differently_spelled_identifier : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Item": { "type": "object", "properties": { "id": { "type": "string", "format": "guid" }, "label": { "type": "string" } } },
            "Items": { "type": "array", "items": { "$ref": "#/definitions/Item" } }
          },
          "properties": { "items": { "$ref": "#/definitions/Items" } }
        }
        """;

    static readonly Guid _id = new("00000000-0000-0000-0000-000000000002");

    BsonDocument _filter;

    async Task Because()
    {
        var typeFormats = new TypeFormats();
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
        var converter = new MongoDBConverter(new ExpandoObjectConverter(typeFormats), typeFormats, readModel, NullLogger<MongoDBConverter>.Instance);
        var indexers = new ArrayIndexers([new ArrayIndexer("[items]", "Id", _id.ToString())]);
        _filter = converter.ToMongoDBProperty(new PropertyPath("[items].label"), indexers).ArrayFilters.First().Document;
    }

    [Fact]
    void should_match_the_guid_the_child_is_stored_with() => Holds(_filter, new BsonBinaryData(_id, GuidRepresentation.Standard)).ShouldBeTrue();

    static bool Holds(BsonValue container, BsonValue wanted) => container switch
    {
        BsonDocument document => document.Elements.Any(element => Holds(element.Value, wanted)),
        BsonArray array => array.Any(item => Holds(item, wanted)),
        _ => container.Equals(wanted)
    };
}
