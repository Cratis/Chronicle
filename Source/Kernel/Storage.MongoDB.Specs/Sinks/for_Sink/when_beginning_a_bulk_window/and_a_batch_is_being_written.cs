// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

/// <summary>
/// The writes of the new window must not overtake a batch that the previous window has already sent.
/// </summary>
public class and_a_batch_is_being_written : given.a_sink_with_gated_bulk_writes
{
    async Task Establish()
    {
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        var flushing = _sink.FlushBulk();
        await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var writing = WriteInANewWindow();

        // Gives a write that does not wait for the batch the time to overtake it.
        await Task.WhenAny(writing, Task.Delay(TimeSpan.FromMilliseconds(500)));
        _releaseFirstFlush.SetResult();
        await writing;
        await Catch.Exception(async () => await flushing);
    }

    [Fact] void should_write_in_the_order_of_the_events() => WrittenValuesFor(_firstKey).ShouldEqual([1, 2]);

    async Task WriteInANewWindow()
    {
        await _sink.BeginBulk();
        await Apply(_firstKey, 2, 2UL);
        await _sink.EndBulk();
    }
}
