// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_a_replay_batch_is_waiting_to_be_sent : given.a_sink_with_gated_bulk_writes
{
    protected override bool UseSeparateReplayCollection => true;

    async Task Establish()
    {
        var context = new ReplayContext(new ReadModelType("bulk-model", ReadModelGeneration.First), "bulk", "revert-bulk", DateTimeOffset.UtcNow);
        await _sink.ResumeReplay(context);
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        var first = _sink.FlushBulk();
        await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Apply(_secondKey, 2, 2UL);
        var second = _sink.FlushBulk();
        var opening = _sink.BeginBulk();
        _releaseFirstFlush.SetResult();
        await opening;
        await Catch.Exception(async () => await first);
        await Catch.Exception(async () => await second);
    }

    [Fact] void should_send_both_batches_to_the_replay_collection() =>
        _replayCollection.Received(2).BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>());

    [Fact] void should_not_send_a_batch_to_the_primary_collection() =>
        _collection.DidNotReceive().BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>());
}
