// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_flushing_an_open_bulk_window;

public class and_a_refused_partition_failed_in_an_earlier_window : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition[] _reported;

    async Task Establish()
    {
        await _sink.FlushBulk();
        await _sink.BeginBulk();
        _rejectNextBatch = true;
        await QueueEvent(Owner, _firstKey, _firstKey, 9UL, 9);
        await QueueEvent(Owner, _secondKey, _firstKey, 10UL, 10);
    }

    async Task Because() => _reported = (await _sink.FlushBulk()).FailedPartitions.ToArray();

    [Fact] void should_report_the_refused_event() => _reported.Single(failure => failure.EventSourceId == _secondKey).EventSequenceNumber.Value.ShouldEqual(10UL);
}
