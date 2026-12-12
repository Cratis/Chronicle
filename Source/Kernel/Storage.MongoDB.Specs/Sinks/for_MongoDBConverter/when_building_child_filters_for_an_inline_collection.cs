// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter;

/// <summary>
/// Pins the filters and stored shape the MongoDB sink produces for inline child collections, byte for byte. They exist
/// so that resolving referenced collections can be shown not to change anything for a collection that is not one.
/// </summary>
public class when_building_child_filters_for_an_inline_collection : Specification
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
                  },
                  "name": { "type": "string" }
                }
              }
            },
            "items": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "id": { "type": "string", "format": "guid" },
                  "label": { "type": "string" }
                }
              }
            }
          }
        }
        """;

    static readonly Guid _tenant = new("00000000-0000-0000-0000-000000000001");

    MongoDBConverter _converter;
    BsonDocument _compositeMatch;
    BsonDocument _scalarMatch;
    MongoDBProperty _compositeProperty;
    MongoDBProperty _scalarProperty;
    BsonArray _wholeList;

    async Task Establish()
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
        _converter = new MongoDBConverter(new ExpandoObjectConverter(typeFormats), typeFormats, readModel, NullLogger<MongoDBConverter>.Instance);
    }

    void Because()
    {
        var reorderedKey = new Dictionary<string, object?> { ["tenant"] = _tenant.ToString(), ["id"] = "a" };
        _compositeMatch = Render(ChildIdentifierFilter.Matching("children.key", reorderedKey, _converter, new PropertyPath("[children].key")));
        _scalarMatch = Render(ChildIdentifierFilter.Matching("items.id", _tenant.ToString(), _converter, new PropertyPath("[items].id")));

        var compositeIndexers = new ArrayIndexers([new ArrayIndexer("[children]", "key", Key(("tenant", _tenant.ToString()), ("id", "a")))]);
        _compositeProperty = _converter.ToMongoDBProperty(new PropertyPath("[children].name"), compositeIndexers);
        var scalarIndexers = new ArrayIndexers([new ArrayIndexer("[items]", "id", _tenant.ToString())]);
        _scalarProperty = _converter.ToMongoDBProperty(new PropertyPath("[items].label"), scalarIndexers);

        var child = Key(("key", Key(("id", "a"), ("tenant", _tenant))), ("name", "target"));
        _wholeList = _converter.ToBsonValue(new List<ExpandoObject> { child }, new PropertyPath("children")).AsBsonArray;
    }

    [Fact]
    void should_match_a_reordered_composite_in_each_stored_order_and_the_raw_form() => _compositeMatch.ToBson().ShouldEqual(new BsonDocument("children.key", new BsonDocument("$in", new BsonArray
    {
        new BsonDocument { ["_id"] = "a", ["tenant"] = new BsonBinaryData(_tenant, GuidRepresentation.Standard) },
        new BsonDocument { ["tenant"] = new BsonBinaryData(_tenant, GuidRepresentation.Standard), ["_id"] = "a" },
        new BsonDocument { ["tenant"] = _tenant.ToString(), ["id"] = "a" }
    })).ToBson());

    [Fact] void should_match_a_scalar_by_its_raw_value() => _scalarMatch.ToBson().ShouldEqual(new BsonDocument("items.id", _tenant.ToString()).ToBson());

    [Fact] void should_address_the_composite_child_through_an_array_filter_property() => _compositeProperty.Property.ShouldEqual("children.$[children].name");

    [Fact]
    void should_filter_the_composite_child_by_each_stored_order_and_the_raw_form() => RenderFilters(_compositeProperty).ShouldEqual(new BsonDocument("children.key", new BsonDocument("$in", new BsonArray
    {
        new BsonDocument { ["_id"] = "a", ["tenant"] = new BsonBinaryData(_tenant, GuidRepresentation.Standard) },
        new BsonDocument { ["tenant"] = new BsonBinaryData(_tenant, GuidRepresentation.Standard), ["_id"] = "a" },
        new BsonDocument { ["tenant"] = _tenant.ToString(), ["id"] = "a" }
    })).ToBson());

    [Fact] void should_address_the_scalar_child_through_an_array_filter_property() => _scalarProperty.Property.ShouldEqual("items.$[items].label");

    [Fact]
    void should_filter_the_scalar_child_by_its_value_in_the_schema_type() => RenderFilters(_scalarProperty).ShouldEqual(
        new BsonDocument("items._id", new BsonBinaryData(_tenant, GuidRepresentation.Standard)).ToBson());

    [Fact]
    void should_store_a_replaced_list_with_renamed_identifiers_and_typed_values() => new BsonDocument("children", _wholeList).ToBson().ShouldEqual(new BsonDocument("children", new BsonArray
    {
        new BsonDocument
        {
            ["key"] = new BsonDocument { ["_id"] = "a", ["tenant"] = new BsonBinaryData(_tenant, GuidRepresentation.Standard) },
            ["name"] = "target"
        }
    }).ToBson());

    static ExpandoObject Key(params (string Name, object Value)[] parts)
    {
        var expando = new ExpandoObject();
        var members = (IDictionary<string, object?>)expando;
        foreach (var (name, value) in parts)
        {
            members[name] = value;
        }

        return expando;
    }

    static BsonDocument Render(FilterDefinition<BsonDocument> filter) =>
        filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

    static byte[] RenderFilters(MongoDBProperty property) => property.ArrayFilters.First().Document.ToBson();
}
