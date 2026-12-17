// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter;

public class when_building_an_array_filter_for_a_referenced_composite_id : a_referenced_collection_with_composite_ids
{
    MongoDBConverter _converter;
    BsonDocument _filter;

    void Establish()
    {
        var typeFormats = new TypeFormats();
        _converter = new MongoDBConverter(new ExpandoObjectConverter(typeFormats), typeFormats, _definition, NullLogger<MongoDBConverter>.Instance);
    }

    void Because()
    {
        var id = new Dictionary<string, object?> { ["tenant"] = "t", ["id"] = "a" };
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, id)]);
        _filter = _converter.ToMongoDBProperty("[items].name", indexers).ArrayFilters.Single().Document;
    }

    [Fact]
    void should_match_reordered_legacy_identifiers_only_when_the_stored_field_is_missing()
    {
        var alternatives = _filter["$or"].AsBsonArray;
        var stored = alternatives.Single(filter => !filter.AsBsonDocument.Contains("items.id"));
        var legacy = alternatives.Single(filter => filter.AsBsonDocument.Contains("items.id"));

        alternatives.Count.ShouldEqual(2);
        legacy["items._id"].ShouldEqual(new BsonDocument("$exists", false));
        legacy["items.id"]["$in"].AsBsonArray.ShouldContain(new BsonDocument { ["id"] = "a", ["tenant"] = "t" });
        stored["items._id"]["$in"].AsBsonArray.ShouldContain(new BsonDocument { ["_id"] = "a", ["tenant"] = "t" });
    }
}
