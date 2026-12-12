// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_CompositeKeyPermutations.when_permuting_a_child_identifier;

public class and_the_input_order_differs : Specification
{
    IReadOnlyList<BsonDocument> _first;
    IReadOnlyList<BsonDocument> _second;

    void Because()
    {
        _first = CompositeKeyPermutations.ForChildIdentifier(new BsonDocument { ["a"] = 1, ["b"] = 2 });
        _second = CompositeKeyPermutations.ForChildIdentifier(new BsonDocument { ["b"] = 2, ["a"] = 1 });
    }

    [Fact] void should_produce_the_same_sequence() => _first.ShouldEqual(_second);
}
