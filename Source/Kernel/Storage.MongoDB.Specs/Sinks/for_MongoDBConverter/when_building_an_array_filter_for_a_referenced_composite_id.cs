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
        var id = new Dictionary<string, object?> { ["scope"] = "a", ["number"] = "42" };
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, id)]);
        _filter = _converter.ToMongoDBProperty("[items].name", indexers).ArrayFilters.Single().Document;
    }

    [Fact]
    void should_match_the_same_identifiers_under_the_stored_and_legacy_fields()
    {
        var alternatives = _filter["$or"].AsBsonArray;
        var stored = alternatives.Single(filter => filter.AsBsonDocument.Contains("items._id"))["items._id"];
        var legacy = alternatives.Single(filter => filter.AsBsonDocument.Contains("items.id"))["items.id"];

        alternatives.Count.ShouldEqual(2);
        legacy.ShouldEqual(stored);
        legacy["$in"].AsBsonArray.ShouldContain(new BsonDocument { ["scope"] = "a", ["number"] = "42" });
    }
}
