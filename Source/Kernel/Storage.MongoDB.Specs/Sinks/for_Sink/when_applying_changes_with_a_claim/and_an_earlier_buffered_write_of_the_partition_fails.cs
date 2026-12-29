// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_an_earlier_buffered_write_of_the_partition_fails(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    SinkClaimResult _claimed;
    FailedPartition[] _remainingFailures;

    async Task Because()
    {
        await _sink.ApplyChangesWithResult("other", ChangesetSettingCountTo(2), 1, SinkWriteMode.Always);
        await Rows.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("count"), new CreateIndexOptions { Unique = true }));
        await _sink.BeginBulk();
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 2, SinkWriteMode.Always);
        _claimed = await Deliver(Claim(), 3);
        _remainingFailures = [.. await _sink.EndBulk()];
    }

    [Fact] void should_not_store_the_claim() => _claimed.Outcome.ShouldEqual(SinkClaimOutcome.NotStored);
    [Fact] void should_fail_the_partition_from_the_buffered_write() => _claimed.WriteResult.FailedPartitions.Single().EventSequenceNumber.Value.ShouldEqual(2UL);
    [Fact] async Task should_leave_the_claimed_write_to_the_retry() => (await _sink.FindOrDefault(_key)).ShouldBeNull();
    [Fact] void should_not_report_the_failure_again() => _remainingFailures.ShouldBeEmpty();
}
