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
/// Finding, updating and removing a child of a referenced collection all convert its identifier the way writing the child does.
/// </summary>
public class when_building_child_filters_for_a_referenced_collection : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Child": { "type": "object", "properties": {
              "key": { "type": "object", "properties": { "id": { "type": "string" }, "tenant": { "type": "string", "format": "guid" } } },
              "name": { "type": "string" }
            } },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } },
            "Item": { "type": "object", "properties": { "id": { "type": "integer" }, "label": { "type": "string" } } },
            "Items": { "type": "array", "items": { "$ref": "#/definitions/Item" } }
          },
          "properties": {
            "children": { "$ref": "#/definitions/Children" },
            "items": { "$ref": "#/definitions/Items" }
          }
        }
        """;

    static readonly Guid _tenant = new("00000000-0000-0000-0000-000000000001");

    MongoDBConverter _converter;
    BsonDocument _dictionaryFilter;
    Exception _unconvertibleError;
    BsonDocument _unconvertibleFilter;
    BsonDocument _integerFilter;
    BsonDocument _integerArrayFilter;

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
        var dictionaryKey = new Dictionary<string, object?> { ["id"] = "a", ["tenant"] = _tenant.ToString() };
        _dictionaryFilter = ArrayFilterOf("[children]", "key", dictionaryKey, "[children].name");

        var unconvertibleKey = Key(("id", "a"), ("tenant", "not-a-guid"));
        _unconvertibleError = Catch.Exception(() => _unconvertibleFilter = ArrayFilterOf("[children]", "key", unconvertibleKey, "[children].name"));

        _integerFilter = Render(ChildIdentifierFilter.Matching("items._id", "42", _converter, new PropertyPath("[items].id")));
        _integerArrayFilter = ArrayFilterOf("[items]", "id", "42", "[items].label");
    }

    [Fact]
    void should_match_a_composite_given_as_a_dictionary_by_its_stored_shape() => _dictionaryFilter["children.key"]["$in"].AsBsonArray.ShouldContain(
        new BsonDocument { ["_id"] = "a", ["tenant"] = new BsonBinaryData(_tenant, GuidRepresentation.Standard) });

    [Fact] void should_not_fail_for_a_composite_part_its_schema_cannot_convert() => _unconvertibleError.ShouldBeNull();

    [Fact]
    void should_match_the_unconvertible_composite_as_given() => _unconvertibleFilter["children.key"]["$in"].AsBsonArray.ShouldContain(
        new BsonDocument { ["_id"] = "a", ["tenant"] = "not-a-guid" });

    [Fact]
    void should_find_a_scalar_by_the_integer_it_is_stored_as() => Holds(_integerFilter, new BsonInt32(42)).ShouldBeTrue();

    [Fact]
    void should_update_a_scalar_by_the_integer_it_is_stored_as() => Holds(_integerArrayFilter, new BsonInt32(42)).ShouldBeTrue();

    BsonDocument ArrayFilterOf(string collection, string identifierProperty, object identifier, string target)
    {
        var indexers = new ArrayIndexers([new ArrayIndexer(collection, identifierProperty, identifier)]);
        return _converter.ToMongoDBProperty(new PropertyPath(target), indexers).ArrayFilters.First().Document;
    }

    static bool Holds(BsonValue container, BsonValue wanted) => container switch
    {
        BsonDocument document => document.Elements.Any(element => Holds(element.Value, wanted)),
        BsonArray array => array.Any(item => Holds(item, wanted)),
        _ => container.Equals(wanted)
    };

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
}
