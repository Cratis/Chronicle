// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter.when_getting_the_stored_child_identifier;

public class and_a_part_is_named_id : given.a_converter_with_a_composite_child_key_schema
{
    BsonValue _identifier;

    void Because() => _identifier = _converter.ToStoredChildIdentifier(new Dictionary<string, object?> { ["id"] = "a" }, _identifierPath);

    [Fact] void should_use_the_stored_member_name() => _identifier.ShouldEqual<BsonValue>(new BsonDocument("_id", "a"));
}
