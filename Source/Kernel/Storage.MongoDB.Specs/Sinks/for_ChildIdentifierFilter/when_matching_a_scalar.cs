// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChildIdentifierFilter;

public class when_matching_a_scalar : Specification
{
    IMongoDBConverter _converter;
    BsonDocument _rendered;

    void Establish() => _converter = Substitute.For<IMongoDBConverter>();

    void Because() => _rendered = ChildIdentifierFilter.Matching("children.key", "x", _converter, "[children].key")
        .Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

    [Fact] void should_preserve_the_exact_equality_filter() => _rendered.ToBson().ShouldEqual(new BsonDocument("children.key", "x").ToBson());
    [Fact] void should_not_use_the_schema_converter() => _converter.ReceivedCalls().ShouldBeEmpty();
}
