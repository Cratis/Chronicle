// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_CompositeKeyPermutations.when_permuting_a_child_identifier;

public class and_a_part_is_a_nested_document : Specification
{
    IReadOnlyList<BsonDocument> _orderings;

    void Because() => _orderings = CompositeKeyPermutations.ForChildIdentifier(new BsonDocument
    {
        ["a"] = 1,
        ["b"] = new BsonDocument { ["c"] = 2, ["d"] = 3 }
    });

    [Fact] void should_combine_each_outer_order_with_each_nested_order() => _orderings.Distinct().Count().ShouldEqual(4);
}
