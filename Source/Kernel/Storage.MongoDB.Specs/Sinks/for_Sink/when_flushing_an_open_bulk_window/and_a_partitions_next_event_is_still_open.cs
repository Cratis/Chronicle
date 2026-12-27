// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_flushing_an_open_bulk_window;

public class and_a_partitions_next_event_is_still_open : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition[] _flushed;
    FailedPartition? _ended;
    Exception _nextFlush;

    async Task Because()
    {
        using var next = (await _sink.BeginEvent(Owner, _firstKey, 9UL, sharesDocuments: true))!;
        _flushed = (await _sink.FlushBulk(Owner)).FailedPartitions.ToArray();
        _ended = next.End();
        _nextFlush = await Catch.Exception(() => _sink.FlushBulk(Owner));
    }

    [Fact] void should_hand_out_only_the_other_partition_from_the_batch() => _flushed.Select(failure => failure.EventSourceId).ShouldEqual([_secondKey]);
    [Fact] void should_give_the_open_event_the_earlier_failure_as_a_real_attempt() =>
        (_ended!.EventSequenceNumber.Value, _ended.IsRefusalOnly).ShouldEqual((1UL, false));
    [Fact] void should_not_confirm_or_report_the_open_events_failure_again() => _nextFlush.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
}
