// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_CompositeKeyPermutations.when_permuting_a_child_identifier;

public class and_there_are_two_parts : Specification
{
    BsonDocument _identifier;
    IReadOnlyList<BsonDocument> _orderings;

    void Establish() => _identifier = new BsonDocument { ["a"] = 1, ["b"] = 2 };

    void Because() => _orderings = CompositeKeyPermutations.ForChildIdentifier(_identifier);

    [Fact] void should_produce_both_orders() => _orderings.ShouldEqual<IReadOnlyList<BsonDocument>>([_identifier, new BsonDocument { ["b"] = 2, ["a"] = 1 }]);
}
