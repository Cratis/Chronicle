// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_the_previous_batch_does_not_settle_in_time : given.a_sink_with_gated_bulk_writes
{
    Exception _openingError;

    protected override TimeSpan WindowWaitTimeout => TimeSpan.FromMilliseconds(100);

    async Task Establish()
    {
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        var oldFlush = _sink.FlushBulk();
        await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _openingError = await Catch.Exception(() => _sink.BeginBulk().WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            _releaseFirstFlush.SetResult();
            await Catch.Exception(async () => await oldFlush);
        }
    }

    [Fact] void should_lose_the_window_rather_than_open_over_the_pending_batch() => _openingError.ShouldBeOfExactType<BulkWindowLost>();
    [Fact] void should_not_leave_a_bulk_window_open() => _sink.IsInBulkMode.ShouldBeFalse();
}
