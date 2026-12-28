// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_a_replay_still_has_an_open_event : given.a_sink_with_gated_bulk_writes
{
    const string Owner = "owner";

    SinkWriteResult _liveWrite;

    protected override bool UseSeparateReplayCollection => true;

    async Task Establish()
    {
        _holdFirstFlush = false;
        await _sink.ResumeReplay(new ReplayContext(new ReadModelType("bulk-model", ReadModelGeneration.First), "bulk", "revert-bulk", DateTimeOffset.UtcNow));
    }

    async Task Because()
    {
        using (var replayed = (await _sink.BeginEvent(Owner, _firstKey, 3UL, sharesDocuments: true))!)
        {
            await WriteFor(replayed, _firstKey, 3);
            await _sink.BeginBulk();
            replayed.End();
        }

        using var live = (await _sink.BeginEvent(Owner, _firstKey, 100UL, sharesDocuments: true))!;
        _liveWrite = await WriteFor(live, _firstKey, 100);
    }

    [Fact] void should_not_refuse_a_live_event_of_the_same_partition() => _liveWrite.IsRefused.ShouldBeFalse();
}
