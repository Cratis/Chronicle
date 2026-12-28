// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ending_a_replay;

public class and_the_final_flush_throws_for_a_named_event : given.a_sink_with_gated_bulk_writes
{
    const string Owner = "owner";

    SinkWriteResult _liveWrite;

    protected override bool UseSeparateReplayCollection => true;

    ReplayContext _context;
    Exception _error;

    async Task Establish()
    {
        _holdFirstFlush = false;
        _throwFirstBatch = true;
        _context = new ReplayContext(new ReadModelType("bulk-model", ReadModelGeneration.First), "bulk", "revert-bulk", DateTimeOffset.UtcNow);
        await _sink.ResumeReplay(_context);
        await QueueEvent(Owner, _firstKey, _firstKey, 3UL, 3);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _sink.EndReplay(_context, Owner));
        using var live = (await _sink.BeginEvent(Owner, _firstKey, 100UL, sharesDocuments: true))!;
        _liveWrite = await WriteFor(live, _firstKey, 100);
    }

    [Fact] void should_fail_with_the_flush_failure() => _error.ShouldEqual(_unexpectedFailure);
    [Fact] void should_not_refuse_a_live_event_of_the_same_partition() => _liveWrite.IsRefused.ShouldBeFalse();
    [Fact] void should_write_the_live_event() => WrittenValuesFor(_firstKey).ShouldEqual([100]);
}
