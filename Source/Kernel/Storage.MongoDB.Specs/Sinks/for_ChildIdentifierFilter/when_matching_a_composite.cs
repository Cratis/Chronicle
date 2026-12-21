// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChildIdentifierFilter;

public class when_matching_a_composite : Specification
{
    readonly IDictionary<string, object?> _raw = new Dictionary<string, object?> { ["id"] = "a", ["code"] = "123" };
    readonly PropertyPath _path = new("[children].key");

    IMongoDBConverter _converter;
    BsonDocument _rendered;

    void Establish()
    {
        _converter = Substitute.For<IMongoDBConverter>();
        _converter.ToStoredChildIdentifier(_raw, _path).Returns(new BsonDocument { ["_id"] = "a", ["code"] = 123 });
    }

    void Because() => _rendered = ChildIdentifierFilter.Matching("children.key", _raw, _converter, _path)
        .Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

    [Fact] void should_only_match_on_the_field() => _rendered.Names.ShouldContainOnly(["children.key"]);

    [Fact]
    void should_match_both_stored_orders_and_both_orders_of_the_legacy_raw_form() => _rendered["children.key"]["$in"].AsBsonArray.ShouldContainOnly(
    [
        new BsonDocument { ["_id"] = "a", ["code"] = 123 },
        new BsonDocument { ["code"] = 123, ["_id"] = "a" },
        new BsonDocument { ["id"] = "a", ["code"] = "123" },
        new BsonDocument { ["code"] = "123", ["id"] = "a" }
    ]);
}
