// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_an_abandoned_replay_covered_an_unreported_rejection : given.a_sink_with_gated_bulk_writes
{
    const string Owner = "owner";

    FailedPartition[] _reported;

    protected override bool UseSeparateReplayCollection => true;

    async Task Establish()
    {
        _holdFirstFlush = false;
        _rejectNextBatch = true;
        await _sink.BeginBulk();
        await QueueEvent(Owner, _firstKey, _firstKey, 8UL, 8);
        await _sink.FlushBulk("another-owner");
        await _sink.ResumeReplay(new ReplayContext(new ReadModelType("bulk-model", ReadModelGeneration.First), "bulk", "revert-bulk", DateTimeOffset.UtcNow));
        await QueueEvent(Owner, _firstKey, _firstKey, 1UL, 1);
    }

    async Task Because()
    {
        await _sink.BeginBulk();
        _reported = (await _sink.FlushBulk(Owner)).FailedPartitions.ToArray();
    }

    [Fact] void should_report_the_partition_from_the_rejected_live_event() => _reported.Single().EventSequenceNumber.Value.ShouldEqual(8UL);
}
