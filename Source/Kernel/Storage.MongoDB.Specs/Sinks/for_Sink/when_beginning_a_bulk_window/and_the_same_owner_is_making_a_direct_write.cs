// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_the_same_owner_is_making_a_direct_write : given.a_sink_with_gated_bulk_writes
{
    int[] _writtenBeforeFlushing;

    async Task Because()
    {
        using var sinkEvent = (await _sink.BeginEvent("owner", _firstKey, 1UL, sharesDocuments: true))!;
        _holdNextConversion = true;
        var writing = _sink.ApplyChangesFor(sinkEvent, _firstKey, Changes(1), 1UL, SinkWriteMode.Always, immediately: true);
        try
        {
            await _conversionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await _sink.BeginBulk().WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _releaseConversion.TrySetResult();
        }

        await writing.WaitAsync(TimeSpan.FromSeconds(5));
        _writtenBeforeFlushing = WrittenValuesFor(_firstKey);
        sinkEvent.End();
    }

    [Fact] void should_not_queue_the_write() => _writtenBeforeFlushing.ShouldEqual([1]);
}
