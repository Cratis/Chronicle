// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_the_direct_write_falls_back_in_a_bulk_window(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    const string JoinedRow = "joined";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_preserve_write_order_without_repeating_the_join(bool immediately)
    {
        var direct = new BsonDocument("_id", _key.Value.ToString());
        await Rows.InsertManyAsync([
            new BsonDocument { { "_id", direct["_id"] }, { "count", 0 }, { WellKnownProperties.Claims, JoinedClaimChanges.Claims(JoinedClaimChanges.Capacity) } },
            new BsonDocument { { "_id", JoinedRow }, { "count", 1 }, { "children", new BsonArray() } }]);
        await _sink.BeginBulk();
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 2, SinkWriteMode.Always);
        var countWhileBuffered = (await Rows.Find(direct).SingleAsync())["count"].ToInt32();

        var claim = Claim();
        var changes = Changes(JoinedClaimChanges.AddingChildTo(1), ChangesetSettingCountTo(3).Changes.Single());
        var result = await _sink.ApplyChangesWithClaim(_key, changes, claim.SequenceNumber, SinkWriteMode.Always, claim, immediately);
        var countBeforeClosing = (await Rows.Find(direct).SingleAsync())["count"].ToInt32();
        var closingFailures = await _sink.EndBulk();

        countWhileBuffered.ShouldEqual(0);
        result.Outcome.ShouldEqual(SinkClaimOutcome.NotStored);
        result.WriteResult.FailedPartitions.ShouldBeEmpty();
        closingFailures.ShouldBeEmpty();
        countBeforeClosing.ShouldEqual(immediately ? 3 : 2);
        var joined = await Rows.Find(new BsonDocument("_id", JoinedRow)).SingleAsync();
        joined["children"].AsBsonArray.Single().AsString.ShouldEqual("child");
        (await CurrentCount()).ShouldEqual(3);
    }
}
