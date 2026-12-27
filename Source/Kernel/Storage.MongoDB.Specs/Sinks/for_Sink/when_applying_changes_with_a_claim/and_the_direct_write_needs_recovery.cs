// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_the_direct_write_needs_recovery(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    const int MaxBsonSize = 16 * 1024 * 1024;
    const string JoinedRow = "joined";

    int? _sizeError;

    protected override MongoSinkHarness CreateHarness()
    {
        var harness = base.CreateHarness();
        harness.CommandFailed = command =>
        {
            if (string.Equals(command.CommandName, "findAndModify", StringComparison.Ordinal) && command.Failure is MongoCommandException error)
            {
                _sizeError = error.Code;
            }
        };
        return harness;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_fall_back_without_adding_the_child_twice(bool exceedsBsonSize)
    {
        var row = new BsonDocument
        {
            { "_id", _key.Value.ToString() },
            { "count", 0 },
            { WellKnownProperties.LastHandledEventSequenceNumber, 0L }
        };
        if (exceedsBsonSize)
        {
            row["padding"] = string.Empty;
            row["padding"] = new string('x', MaxBsonSize - row.ToBson().Length - 32);
        }
        else
        {
            row[WellKnownProperties.Claims] = JoinedClaimChanges.Claims(JoinedClaimChanges.Capacity);
        }

        await Rows.InsertManyAsync([row, new BsonDocument { { "_id", JoinedRow }, { "count", 1 }, { "children", new BsonArray() } }]);
        var claim = Claim();
        var changes = Changes(JoinedClaimChanges.AddingChildTo(1), ChangesetSettingCountTo(3).Changes.Single());
        var result = await _sink.ApplyChangesWithClaim(_key, changes, claim.SequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark, claim);

        result.Outcome.ShouldEqual(SinkClaimOutcome.NotStored);
        result.WriteResult.FailedPartitions.ShouldBeEmpty();
        (await _sink.HasClaim(_key, claim)).ShouldBeFalse();
        (await CurrentCount()).ShouldEqual(3);
        var joined = await Rows.Find(new BsonDocument("_id", JoinedRow)).SingleAsync();
        joined["children"].AsBsonArray.Single().AsString.ShouldEqual("child");
        if (exceedsBsonSize)
        {
            (_sizeError is 10334 or 17419 or 17420).ShouldBeTrue();
        }
        else
        {
            _sizeError.ShouldBeNull();
        }
    }
}
