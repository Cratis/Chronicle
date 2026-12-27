// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replacing_isolated;

[Collection(MongoDBCollection.Name)]
public class and_the_row_holds_a_claim(MongoDBFixture fixture) : when_applying_changes_with_a_claim.given.a_mongo_claim(fixture)
{
    IsolatedReplaceResult _result;
    BsonDocument _row;

    async Task Because()
    {
        await Rows.InsertOneAsync(new BsonDocument { { "_id", _key.Value.ToString() }, { "__claims", new BsonArray { "claim" } } });
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = 3;
        _result = await _sink.ReplaceIsolated(_key, state, 10);
        _row = await Rows.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    }

    [Fact] void should_replace_the_row() => _result.ShouldEqual(IsolatedReplaceResult.Replaced);
    [Fact] void should_drop_the_claim() => _row.Contains("__claims").ShouldBeFalse();
}
