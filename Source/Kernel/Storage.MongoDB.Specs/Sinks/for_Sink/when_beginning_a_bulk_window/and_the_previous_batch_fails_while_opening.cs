// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_the_previous_batch_fails_while_opening : given.a_sink_with_gated_bulk_writes
{
    BulkFlushResult _firstFlush;
    BulkFlushResult _nextFlush;

    async Task Establish()
    {
        _throwFirstBatch = true;
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        var oldFlush = _sink.FlushBulk();
        await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var opening = _sink.BeginBulk();
        _releaseFirstFlush.SetResult();
        await opening;
        await Catch.Exception(async () => await oldFlush);

        _firstFlush = await _sink.FlushBulk();
        _nextFlush = await _sink.FlushBulk();
    }

    [Fact] void should_still_report_the_previous_failure() => _firstFlush.FailedPartitions.Single().EventSourceId.ShouldEqual(_firstKey);
    [Fact] void should_not_taint_the_new_window_with_the_previous_failure() => _nextFlush.FailedPartitions.ShouldBeEmpty();
}
