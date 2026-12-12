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
        _converted = Render(ChildIdentifierFilter.Matching("items._id", _identifier.ToString(), _converter, "[items].id"));
        _unconverted = Render(ChildIdentifierFilter.Matching("items._id", "x", _converter, "[items].id"));
        _condition = ChildIdentifierFilter.ScalarCondition(new BsonBinaryData(_identifier, GuidRepresentation.Standard), _identifier.ToString());
    }

    [Fact]
    void should_match_the_stored_and_the_raw_value_under_the_stored_and_the_unrenamed_field() => _converted.ToBson().ShouldEqual(new BsonDocument("$or", new BsonArray
    {
        new BsonDocument("items._id", new BsonDocument("$in", new BsonArray { new BsonBinaryData(_identifier, GuidRepresentation.Standard), _identifier.ToString() })),
        new BsonDocument("items.id", new BsonDocument("$in", new BsonArray { new BsonBinaryData(_identifier, GuidRepresentation.Standard), _identifier.ToString() }))
    }).ToBson());

    [Fact]
    void should_match_the_stored_and_the_raw_value_in_an_array_filter() => _condition.ShouldEqual(new BsonDocument("$in", new BsonArray
    {
        new BsonBinaryData(_identifier, GuidRepresentation.Standard),
        _identifier.ToString()
    }));

    [Fact]
    void should_keep_an_exact_match_when_the_stored_value_is_the_raw_one() => _unconverted.ToBson().ShouldEqual(new BsonDocument("$or", new BsonArray
    {
        new BsonDocument("items._id", "x"),
        new BsonDocument("items.id", "x")
    }).ToBson());

    static BsonDocument Render(FilterDefinition<BsonDocument> filter) =>
        filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

    static BsonValue Convert(object? input) => input is string text && Guid.TryParse(text, out var guid)
        ? new BsonBinaryData(guid, GuidRepresentation.Standard)
        : new BsonString((string)input!);
}
