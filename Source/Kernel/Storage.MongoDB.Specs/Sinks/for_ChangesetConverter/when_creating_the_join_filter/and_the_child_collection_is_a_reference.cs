// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChangesetConverter.when_creating_the_join_filter;

/// <summary>
/// A child join under a referenced collection still reaches children stored with their Guid identifier as text, as they were before referenced collections were typed.
/// </summary>
public class and_the_child_collection_is_a_reference : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Member": { "type": "object", "properties": { "id": { "type": "string", "format": "guid" }, "stamped": { "type": "string" } } },
            "Members": { "type": "array", "items": { "$ref": "#/definitions/Member" } }
          },
          "properties": { "members": { "$ref": "#/definitions/Members" } }
        }
        """;

    static readonly Guid _member = new("00000000-0000-0000-0000-000000000001");

    ChangesetConverter _converter;
    BsonDocument _filter;

    async Task Establish()
    {
        var readModel = new ReadModelDefinition(
            "parents",
            "parents",
            "Parents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(SchemaJson) },
            []);
        var typeFormats = new TypeFormats();
        var expandoObjectConverter = new ExpandoObjectConverter(typeFormats);
        _converter = new ChangesetConverter(
            readModel,
            new MongoDBConverter(expandoObjectConverter, typeFormats, readModel, NullLogger<MongoDBConverter>.Instance),
            Substitute.For<ISinkCollections>(),
            expandoObjectConverter);
    }

    void Because()
    {
        var indexers = new ArrayIndexers([new ArrayIndexer("[members]", "id", _member.ToString())]);
        var key = new Key("root", indexers);
        var joined = new Joined(new ExpandoObject(), "root", new PropertyPath("id"), indexers, []);
        var filter = _converter.CreateJoinFilter(key, _converter.CreateJoinFilterTarget(key, joined));
        _filter = filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));
    }

    [Fact] void should_match_the_stored_guid() => Holds(_filter, new BsonBinaryData(_member, GuidRepresentation.Standard)).ShouldBeTrue();
    [Fact] void should_match_the_guid_stored_as_text() => Holds(_filter, new BsonString(_member.ToString())).ShouldBeTrue();

    static bool Holds(BsonValue container, BsonValue wanted) => container switch
    {
        BsonDocument document => document.Elements.Any(element => Holds(element.Value, wanted)),
        BsonArray array => array.Any(item => Holds(item, wanted)),
        _ => container.Equals(wanted)
    };
}
