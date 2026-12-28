// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_a_second_owner_opens_an_event_during_a_write : given.a_sink_with_gated_bulk_writes
{
    bool _writeWaited;

    Task Establish() => _sink.BeginBulk();

    async Task Because()
    {
        using var first = (await _sink.BeginEvent("first-owner", _firstKey, 1UL, sharesDocuments: true))!;
        await WriteFor(first, _firstKey, 1);
        _holdNextConversion = true;
        var writing = WriteFor(first, _firstKey, 2);
        Task<SinkEvent?>? opening = null;
        try
        {
            await _conversionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            opening = _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true).AsTask();
            await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _releaseConversion.SetResult();
            _writeWaited = await Task.WhenAny(writing, Task.Delay(TimeSpan.FromMilliseconds(250))) != writing;
        }
        finally
        {
            _releaseConversion.TrySetResult();
            _releaseFirstFlush.TrySetResult();
        }

        await Task.WhenAll(opening, writing).WaitAsync(TimeSpan.FromSeconds(5));
        first.End();
        (await opening)!.Dispose();
    }

    [Fact] void should_wait_for_the_queued_write() => _writeWaited.ShouldBeTrue();
    [Fact] void should_send_the_writes_in_order() => WrittenValuesFor(_firstKey).ShouldEqual([1, 2]);
}
