// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ending_bulk;

public class and_another_owner_has_an_unreported_rejection : given.a_sink_with_gated_bulk_writes
{
    const string Owner = "owner";
    const string EndingOwner = "another-owner";

    SinkWriteResult _laterWrite;
    FailedPartition? _reported;

    async Task Establish()
    {
        _holdFirstFlush = false;
        _rejectNextBatch = true;
        await _sink.BeginBulk();
        await QueueEvent(Owner, _firstKey, _firstKey, 3UL, 3);
        using var other = (await _sink.BeginEvent(EndingOwner, _secondKey, 4UL, sharesDocuments: true))!;
        other.End();
    }

    async Task Because()
    {
        await _sink.EndBulk(EndingOwner);
        using var later = (await _sink.BeginEvent(Owner, _firstKey, 5UL, sharesDocuments: true))!;
        _laterWrite = await WriteFor(later, _firstKey, 5);
        _reported = later.End();
    }

    [Fact] void should_refuse_the_later_event_of_the_partition() => _laterWrite.IsRefused.ShouldBeTrue();
    [Fact] void should_not_write_the_later_event() => WrittenValuesFor(_firstKey).ShouldBeEmpty();
    [Fact] void should_report_the_partition_from_the_rejected_event() => _reported!.EventSequenceNumber.Value.ShouldEqual(3UL);
}
