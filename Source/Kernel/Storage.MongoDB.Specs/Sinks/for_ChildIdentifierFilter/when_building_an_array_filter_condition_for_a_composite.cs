// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChildIdentifierFilter;

public class when_building_an_array_filter_condition_for_a_composite : Specification
{
    readonly BsonDocument _stored = new() { ["a"] = 1, ["b"] = 2 };
    BsonValue _condition;

    void Because() => _condition = ChildIdentifierFilter.Condition(_stored, new Dictionary<string, object?> { ["b"] = 2, ["a"] = 1 });

    [Fact]
    void should_match_each_order_without_duplicating_the_raw_form() => _condition.ShouldEqual<BsonValue>(new BsonDocument("$in", new BsonArray
    {
        _stored,
        new BsonDocument { ["b"] = 2, ["a"] = 1 }
    }));
}
