// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_beginning_a_bulk_window;

public class and_a_write_is_rejected_while_the_second_owners_event_opens : given.a_sink_with_gated_bulk_writes
{
    SinkWriteResult _firstAttempt;
    FailedPartition? _failure;

    async Task Establish()
    {
        _rejectNextBatch = true;
        await _sink.BeginBulk();
        await QueueEvent("first-owner", _firstKey, _firstKey, 1UL, 1);
    }

    async Task Because()
    {
        var opening = _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true).AsTask();
        try
        {
            await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _releaseFirstFlush.TrySetResult();
        }

        using (var second = (await opening.WaitAsync(TimeSpan.FromSeconds(5)))!)
        {
            _firstAttempt = await Count(second);
            _failure = second.End();
        }

        using var retry = (await _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true))!;
        await Count(retry);
        retry.End();
    }

    [Fact] void should_refuse_the_second_owners_first_write() => _firstAttempt.IsRefused.ShouldBeTrue();
    [Fact] void should_report_the_second_owners_event_for_retry() => _failure!.EventSourceId.ShouldEqual(_secondKey);
    [Fact] void should_count_the_second_owners_event_once() => WrittenValuesFor(_secondKey).ShouldEqual([1]);

    Task<SinkWriteResult> Count(SinkEvent sinkEvent) => WriteFor(sinkEvent, _secondKey, WrittenValuesFor(_secondKey).LastOrDefault() + 1);
}
