// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_the_row_holds_the_maximum_number_of_claims(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    readonly BsonArray _claims = new(Enumerable.Range(0, 5000).Select(position => new BsonString($"claim-{position}")));
    SinkClaimOutcome _outcome;

    async Task Because()
    {
        await Rows.InsertOneAsync(new BsonDocument { { "_id", _key.Value.ToString() }, { "__claims", _claims } });
        _outcome = (await Deliver(Claim(), 2)).Outcome;
    }

    [Fact] void should_not_store_another_claim() => _outcome.ShouldEqual(SinkClaimOutcome.NotStored);
    [Fact] async Task should_still_write_the_row() => (await CurrentCount()).ShouldEqual(2);
    [Fact] async Task should_keep_every_claim() => (await Rows.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["__claims"].ShouldEqual(_claims);
}
