// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_removing_a_child_from_all;

public class and_an_earlier_write_is_being_flushed : given.a_bulk_sink_recording_what_is_written_before_a_removal
{
    async Task Because()
    {
        var flushing = _sink.FlushBulk();
        await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var removing = RemoveChildFromAll();

        // Gives a removal that does not wait for the flush the time to overtake it.
        await Task.WhenAny(removing, Task.Delay(TimeSpan.FromMilliseconds(500)));
        _releaseFirstFlush.SetResult();
        await Task.WhenAll(flushing, removing).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_store_the_earlier_write_first() => _writtenBeforeRemoval.ShouldEqual(1);
}
