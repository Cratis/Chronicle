// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChildIdentifierFilter;

public class when_matching_a_referenced_scalar : Specification
{
    static readonly Guid _identifier = new("00000000-0000-0000-0000-000000000001");

    IMongoDBConverter _converter;
    BsonDocument _converted;
    BsonDocument _unconverted;
    BsonValue _condition;

    void Establish()
    {
        _converter = Substitute.For<IMongoDBConverter>();
        _converter.IsReferencedChildPath(Arg.Any<PropertyPath>()).Returns(true);
        _converter.ToStoredChildIdentifier(Arg.Any<object>(), Arg.Any<PropertyPath>()).Returns(callInfo => Convert(callInfo.ArgAt<object>(0)));
    }

    void Because()
    {
        _converted = Render(ChildIdentifierFilter.MatchingInRoot("items._id", _identifier.ToString(), _converter, "[items].id"));
        _unconverted = Render(ChildIdentifierFilter.Matching("_id", "x", _converter, "[items].id"));
        _condition = ChildIdentifierFilter.ScalarCondition(new BsonBinaryData(_identifier, GuidRepresentation.Standard), _identifier.ToString());
    }

    [Fact]
    void should_match_either_representation_and_only_use_the_alias_if_the_same_child_lacks_the_stored_field()
    {
        var alternatives = new BsonArray
        {
            new BsonDocument("_id", _condition),
            new BsonDocument { ["_id"] = new BsonDocument("$exists", false), ["id"] = _condition }
        };
        _converted.ShouldEqual(new BsonDocument("items", new BsonDocument("$elemMatch", new BsonDocument("$or", alternatives))));
    }

    [Fact]
    void should_match_the_stored_and_the_raw_value_in_an_array_filter() => _condition.ShouldEqual(new BsonDocument("$in", new BsonArray
    {
        new BsonBinaryData(_identifier, GuidRepresentation.Standard),
        _identifier.ToString()
    }));

    [Fact]
    void should_keep_an_exact_match_when_the_stored_value_is_the_raw_one() => _unconverted.ShouldEqual(new BsonDocument("$or", new BsonArray
    {
        new BsonDocument("_id", "x"),
        new BsonDocument { ["_id"] = new BsonDocument("$exists", false), ["id"] = "x" }
    }));

    static BsonDocument Render(FilterDefinition<BsonDocument> filter) =>
        filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

    static BsonValue Convert(object? input) => input is string text && Guid.TryParse(text, out var guid)
        ? new BsonBinaryData(guid, GuidRepresentation.Standard)
        : new BsonString((string)input!);
}
