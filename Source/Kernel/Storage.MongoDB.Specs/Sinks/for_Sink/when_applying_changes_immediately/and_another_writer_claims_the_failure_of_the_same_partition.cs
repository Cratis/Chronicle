// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_another_writer_claims_the_failure_of_the_same_partition(MongoDBFixture fixture) : given.a_controlled_mongo_sink(fixture)
{
    FailedPartition[] _immediate;
    BsonDocument? _document;

    async Task Establish()
    {
        _holdFirstBatch = true;
        await RejectDuplicateCounts();
        await QueueBelowThreshold();
    }

    async Task Because()
    {
        var threshold = ReachThreshold();
        await _batchStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var immediate = _sink.ApplyChangesImmediately(_queuedKey, Changes(1001), 1001UL, SinkWriteMode.Always);
        _releaseBatch.SetResult();
        await threshold;
        _immediate = (await immediate).ToArray();
        await _sink.EndBulk();
        _document = await Document(_queuedKey);
    }

    [Fact] void should_report_the_failed_event_to_the_immediate_writer() => _immediate.Single().EventSequenceNumber.Value.ShouldEqual(1UL);
    [Fact] void should_not_write_past_the_failed_event() => _document.ShouldBeNull();
}
