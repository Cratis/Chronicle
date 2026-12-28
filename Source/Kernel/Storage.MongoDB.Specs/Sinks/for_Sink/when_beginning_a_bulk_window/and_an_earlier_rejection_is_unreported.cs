// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_an_earlier_rejection_is_unreported : given.a_sink_with_a_rejected_shared_write
{
    SinkWriteResult _laterWrite;

    async Task Establish() => await _sink.FlushBulk("another-owner");

    async Task Because()
    {
        await _sink.BeginBulk();
        using var later = (await _sink.BeginEvent(Owner, _firstKey, 5UL, sharesDocuments: true))!;
        _laterWrite = await WriteFor(later, _firstKey, 5);
    }

    [Fact] void should_refuse_a_later_event_of_the_rejected_partition() => _laterWrite.IsRefused.ShouldBeTrue();
}
