// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_CompositeKeyPermutations.when_permuting_a_child_identifier;

public class and_the_orderings_exceed_the_bound : Specification
{
    BsonDocument _given;
    BsonDocument _canonical;
    IReadOnlyList<BsonDocument> _orderings;

    void Establish()
    {
        _given = new BsonDocument { ["f"] = 6, ["e"] = 5, ["d"] = 4, ["c"] = 3, ["b"] = 2, ["a"] = 1 };
        _canonical = new BsonDocument { ["a"] = 1, ["b"] = 2, ["c"] = 3, ["d"] = 4, ["e"] = 5, ["f"] = 6 };
    }

    void Because() => _orderings = CompositeKeyPermutations.ForChildIdentifier(_given);

    [Fact] void should_only_produce_the_canonical_and_given_orders() => _orderings.ShouldEqual<IReadOnlyList<BsonDocument>>([_canonical, _given]);
}
