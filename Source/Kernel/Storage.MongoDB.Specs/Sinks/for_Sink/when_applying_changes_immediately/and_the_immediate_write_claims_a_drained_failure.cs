// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_the_immediate_write_claims_a_drained_failure(MongoDBFixture fixture) : given.a_bulk_sink(fixture)
{
    SinkWriteResult _immediate;
    Exception _laterFlushError;

    async Task Establish()
    {
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, Changes(1), 1UL);
    }

    async Task Because()
    {
        _immediate = await _sink.ApplyChangesImmediatelyWithResult(_futureKey, Changes(2), 2UL, SinkWriteMode.Always);
        _laterFlushError = await Catch.Exception(_sink.FlushBulk);
    }

    [Fact] void should_hand_the_drained_failure_to_the_immediate_write() => _immediate.FailedPartitions.Single().EventSourceId.ShouldEqual(_queuedKey);
    [Fact] async Task should_still_store_the_write_of_the_other_partition() => (await Document(_futureKey))!["count"].AsInt32.ShouldEqual(2);
    [Fact] void should_keep_the_window_marked_as_failed() => _laterFlushError.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
}
