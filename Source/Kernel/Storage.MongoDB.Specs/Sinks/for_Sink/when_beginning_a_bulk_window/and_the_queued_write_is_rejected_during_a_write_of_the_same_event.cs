// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_the_queued_write_is_rejected_during_a_write_of_the_same_event : given.a_sink_with_gated_bulk_writes
{
    SinkWriteResult _result;
    FailedPartition? _failure;

    Task Establish() => _sink.BeginBulk();

    async Task Because()
    {
        using var first = (await _sink.BeginEvent("first-owner", _firstKey, 1UL, sharesDocuments: true))!;
        await WriteFor(first, _firstKey, 1);
        _rejectNextBatch = true;
        _holdNextConversion = true;
        var writing = WriteFor(first, _firstKey, 2);
        Task<SinkEvent?>? opening = null;
        try
        {
            await _conversionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            opening = _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true).AsTask();
            await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _releaseFirstFlush.TrySetResult();
            if (opening is not null) await opening.WaitAsync(TimeSpan.FromSeconds(5));
            _releaseConversion.TrySetResult();
        }

        _result = await writing.WaitAsync(TimeSpan.FromSeconds(5));
        _failure = first.End();
        (await opening)!.Dispose();
    }

    [Fact] void should_refuse_the_write() => _result.IsRefused.ShouldBeTrue();
    [Fact] void should_not_write_any_of_the_event() => WrittenValuesFor(_firstKey).ShouldBeEmpty();
    [Fact] void should_report_the_event_for_retry() => _failure!.EventSequenceNumber.Value.ShouldEqual(1UL);
}
