// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_two_writers_insert_the_same_row(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_record_each_distinct_claim_once(bool sameClaim)
    {
        await _harness.Database.CreateCollectionAsync(ContainerName);
        var first = Claim();
        var second = sameClaim ? first : Claim("two");
        var results = await Task.WhenAll(Deliver(first, 1), Deliver(second, 1));

        results.Count(result => result.Outcome == SinkClaimOutcome.Stored).ShouldEqual(sameClaim ? 1 : 2);
        results.Count(result => result.Outcome == SinkClaimOutcome.AlreadyClaimed).ShouldEqual(sameClaim ? 1 : 0);
        (await Rows.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty)).ShouldEqual(1L);
        (await _sink.HasClaim(_key, first)).ShouldBeTrue();
        (await _sink.HasClaim(_key, second)).ShouldBeTrue();
    }
}
