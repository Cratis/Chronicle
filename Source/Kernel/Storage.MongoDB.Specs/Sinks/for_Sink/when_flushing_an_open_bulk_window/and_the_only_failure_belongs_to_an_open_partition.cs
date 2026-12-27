// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_flushing_an_open_bulk_window;

public class and_the_only_failure_belongs_to_an_open_partition : given.a_sink_with_gated_bulk_writes
{
    Exception _flushError;
    FailedPartition? _ended;

    async Task Establish()
    {
        _holdFirstFlush = false;
        _rejectNextBatch = true;
        await _sink.BeginBulk();
        await QueueEvent("owner", _firstKey, _firstKey, 8UL, 1);
    }

    async Task Because()
    {
        using var next = (await _sink.BeginEvent("owner", _firstKey, 9UL, sharesDocuments: true))!;
        _flushError = await Catch.Exception(() => _sink.FlushBulk("owner"));
        _ended = next.End();
    }

    [Fact] void should_not_confirm_the_window_when_its_only_failure_is_withheld() => _flushError.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
    [Fact] void should_report_the_earlier_failure_when_the_event_ends() => _ended!.EventSequenceNumber.Value.ShouldEqual(8UL);
}
