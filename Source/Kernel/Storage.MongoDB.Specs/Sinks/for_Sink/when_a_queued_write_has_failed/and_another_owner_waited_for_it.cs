// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

public class and_another_owner_waited_for_it : given.a_sink_with_gated_bulk_writes
{
    const string Owner = "owner";

    readonly Key _unrelatedKey = new("unrelated", ArrayIndexers.NoIndexers);
    SinkWriteResult _nextWrite;

    async Task Establish()
    {
        _holdFirstFlush = false;
        _rejectNextBatch = true;
        await _sink.BeginBulk();
        await QueueEvent(Owner, _firstKey, _firstKey, 3UL, 3);
        using var other = (await _sink.BeginEvent("another-owner", _secondKey, 4UL, sharesDocuments: true))!;
        other.End();
    }

    async Task Because()
    {
        using var next = (await _sink.BeginEvent(Owner, _unrelatedKey, 5UL, sharesDocuments: true))!;
        _nextWrite = await WriteFor(next, _unrelatedKey, 5);
        next.End();
    }

    [Fact] void should_apply_the_next_write() => _nextWrite.IsRefused.ShouldBeFalse();
    [Fact] void should_report_the_rejected_partition_with_it() => _nextWrite.FailedPartitions.Single().EventSourceId.ShouldEqual(_firstKey);
    [Fact] void should_report_it_from_the_rejected_event() => _nextWrite.FailedPartitions.Single().EventSequenceNumber.Value.ShouldEqual(3UL);
}
