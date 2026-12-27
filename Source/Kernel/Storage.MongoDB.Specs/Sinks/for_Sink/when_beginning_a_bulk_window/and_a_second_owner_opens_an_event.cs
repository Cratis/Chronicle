// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_a_second_owner_opens_an_event : given.a_sink_with_gated_bulk_writes
{
    int[] _sentWhenTheSecondOwnerWrote;

    async Task Establish()
    {
        _holdFirstFlush = false;
        await _sink.BeginBulk();
        await QueueEvent("first-owner", _firstKey, _firstKey, 1UL, 1);
    }

    async Task Because()
    {
        await QueueEvent("second-owner", _secondKey, _secondKey, 2UL, 1);
        _sentWhenTheSecondOwnerWrote = WrittenValuesFor(_secondKey);
        await QueueEvent("first-owner", _firstKey, _firstKey, 3UL, 2);
    }

    [Fact] void should_send_the_second_owners_write_without_waiting_for_a_flush() => _sentWhenTheSecondOwnerWrote.ShouldEqual([1]);
    [Fact] void should_keep_sending_directly_after_the_second_owners_event_has_ended() => WrittenValuesFor(_firstKey).ShouldEqual([1, 2]);
}
