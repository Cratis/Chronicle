// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_the_sink_is_cancelled_while_opening : given.a_sink_with_gated_bulk_writes
{
    Exception _openingError;

    async Task Establish()
    {
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        var oldFlush = _sink.FlushBulk();
        await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var opening = _sink.BeginBulk();
        using var deadline = new CancellationTokenSource();
        var shutdown = _sink.EndBulk(deadline.Token);
        await deadline.CancelAsync();
        try
        {
            _openingError = await Catch.Exception(() => opening.WaitAsync(TimeSpan.FromSeconds(5)));
            await shutdown.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _releaseFirstFlush.SetResult();
            await Catch.Exception(async () => await oldFlush);
        }
    }

    [Fact] void should_cancel_the_opening_without_waiting_for_the_driver() => (_openingError is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_not_leave_a_bulk_window_open() => _sink.IsInBulkMode.ShouldBeFalse();
}
