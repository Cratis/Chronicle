// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_the_row_cannot_fit_the_claim(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    SinkClaimOutcome _outcome;
    int? _code;

    protected override MongoSinkHarness CreateHarness()
    {
        var harness = base.CreateHarness();
        harness.CommandFailed = command =>
        {
            if (string.Equals(command.CommandName, "findAndModify", StringComparison.Ordinal) && command.Failure is MongoCommandException failure)
            {
                _code = failure.Code;
            }
        };
        return harness;
    }

    async Task Because()
    {
        const int maxBsonSize = 16 * 1024 * 1024;
        var row = new BsonDocument { { "_id", _key.Value.ToString() }, { "padding", string.Empty } };
        row["padding"] = new string('x', maxBsonSize - row.ToBson().Length - 80);
        await Rows.InsertOneAsync(row);
        _outcome = (await Deliver(Claim(), 2)).Outcome;
    }

    [Fact] void should_encounter_a_server_size_error() => (_code is 10334 or 17419 or 17420).ShouldBeTrue();
    [Fact] void should_not_store_a_claim() => _outcome.ShouldEqual(SinkClaimOutcome.NotStored);
    [Fact] async Task should_still_write_the_row() => (await CurrentCount()).ShouldEqual(2);
    [Fact] async Task should_not_hold_the_claim() => (await _sink.HasClaim(_key, Claim())).ShouldBeFalse();
}
