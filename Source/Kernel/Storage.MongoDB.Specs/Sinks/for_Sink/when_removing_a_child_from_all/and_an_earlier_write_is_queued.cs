// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_removing_a_child_from_all;

public class and_an_earlier_write_is_queued : given.a_bulk_sink_recording_what_is_written_before_a_removal
{
    void Establish() => _holdFirstFlush = false;

    async Task Because() => await RemoveChildFromAll();

    [Fact] void should_store_the_earlier_write_first() => _writtenBeforeRemoval.ShouldEqual(1);
}
