// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_earlier_writes_are_buffered(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    SinkClaimResult _claimed;
    BsonDocument _written;

    async Task Because()
    {
        await _sink.ApplyChangesWithResult("removed", ChangesetSettingCountTo(1), 1, SinkWriteMode.Always);
        await Rows.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("count"), new CreateIndexOptions { Unique = true }));
        await _sink.BeginBulk();
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 2, SinkWriteMode.Always);
        await _sink.ApplyChangesWithResult("removed", Changes(new Removed(new ExpandoObject())), 3, SinkWriteMode.Always);
        await _sink.ApplyChangesWithResult("conflict", ChangesetSettingCountTo(2), 4, SinkWriteMode.Always);
        _claimed = await Deliver(Claim(), 3);
        _written = await Rows.Find(Builders<BsonDocument>.Filter.Eq("_id", _key.Value.ToString())).SingleAsync();
        await _sink.EndBulk();
    }

    [Fact] void should_store_the_claim() => _claimed.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
    [Fact] void should_write_after_the_buffered_update() => _written["count"].ToInt32().ShouldEqual(3);
    [Fact] void should_return_the_drained_duplicate_key_failure() => _claimed.WriteResult.FailedPartitions.Single().Reason.ShouldContain("11000");
    [Fact] async Task should_apply_the_buffered_removal() => (await _sink.FindOrDefault("removed")).ShouldBeNull();
}
