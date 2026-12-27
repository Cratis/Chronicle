// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class after_a_window_with_two_owners_ended : given.a_sink_with_gated_bulk_writes
{
    int[] _beforeFlushing;

    async Task Establish()
    {
        _holdFirstFlush = false;
        await _sink.BeginBulk();
        using var first = (await _sink.BeginEvent("first-owner", _firstKey, 1UL, sharesDocuments: true))!;
        using var second = (await _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true))!;
        first.End();
        second.End();
        await _sink.EndBulk();
    }

    async Task Because()
    {
        await _sink.BeginBulk();
        using var first = (await _sink.BeginEvent("first-owner", _firstKey, 3UL, sharesDocuments: true))!;
        await _sink.ApplyChangesFor(first, _firstKey, Changes(3), 3UL, SinkWriteMode.Always, immediately: false);
        first.End();
        _beforeFlushing = WrittenValuesFor(_firstKey);
        await _sink.FlushBulk();
    }

    [Fact] void should_hold_the_write_until_the_new_window_is_flushed() => _beforeFlushing.ShouldBeEmpty();
    [Fact] void should_send_the_write_when_the_new_window_is_flushed() => WrittenValuesFor(_firstKey).ShouldEqual([3]);
}
