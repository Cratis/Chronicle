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
/// A projection that replaces a whole child collection must store each child the way adding it one by one does:
/// id renamed to _id and values typed by the item schema. A value the schema cannot represent is kept
/// untyped instead of failing the write.
/// </summary>
public class when_converting_a_list_of_child_documents_to_bson_value : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "children": { "type": "array", "items": { "type": "object", "properties": {
              "id": { "type": "string" },
              "ownerId": { "type": "string", "format": "guid" }
            } } }
          }
        }
        """;

    readonly Guid _ownerId = Guid.NewGuid();
    ExpandoObjectConverter _expandoObjectConverter;
    JsonSchema _schema;
    MongoDBConverter _converter;
    ExpandoObject _convertible;
    ExpandoObject _unconvertible;
    BsonArray _result;

    void Establish()
    {
        var typeFormats = new TypeFormats();
        _schema = JsonSchema.FromJson(SchemaJson);
        var model = new ReadModelDefinition(
            "documents",
            "documents",
            "Documents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = _schema },
            []);
        _expandoObjectConverter = new ExpandoObjectConverter(typeFormats);
        _converter = new(_expandoObjectConverter, typeFormats, model, NullLogger<MongoDBConverter>.Instance);
        _convertible = Child("first", _ownerId.ToString());
        _unconvertible = Child("second", "not-a-guid");
    }

    void Because() => _result = _converter.ToBsonValue(new List<ExpandoObject> { _convertible, _unconvertible }, new PropertyPath("children")).AsBsonArray;

    [Fact] void should_store_a_child_as_adding_it_does() => _result[0].ShouldEqual(_expandoObjectConverter.ToBsonDocument(_convertible, _schema.Properties["children"].Item!));
    [Fact] void should_rename_the_child_id() => _result[0].AsBsonDocument.Contains("_id").ShouldBeTrue();
    [Fact] void should_type_the_child_values_by_the_schema() => _result[0]["ownerId"].BsonType.ShouldNotEqual(BsonType.String);
    [Fact] void should_keep_a_child_its_schema_cannot_represent_untyped() => _result[1]["ownerId"].ShouldEqual(new BsonString("not-a-guid"));

    static ExpandoObject Child(string id, string ownerId)
    {
        var child = new ExpandoObject();
        var values = (IDictionary<string, object?>)child;
        values["id"] = id;
        values["ownerId"] = ownerId;
        return child;
    }
}
