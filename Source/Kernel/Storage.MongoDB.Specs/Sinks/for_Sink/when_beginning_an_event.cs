// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_beginning_an_event : given.a_sink_with_gated_bulk_writes
{
    bool _openingWaited;

    Task Establish() => _sink.BeginBulk();

    async Task Because()
    {
        using var first = (await _sink.BeginEvent("first-owner", _firstKey, 1UL, sharesDocuments: true))!;
        await WriteFor(first, _firstKey, 1);
        var opening = _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true).AsTask();
        try
        {
            await _firstFlushStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _openingWaited = !opening.IsCompleted;
            var continuing = WriteFor(first, _firstKey, 2);
            _releaseFirstFlush.SetResult();
            await Task.WhenAll(opening, continuing).WaitAsync(TimeSpan.FromSeconds(5));
            first.End();

            using var second = (await opening)!;
            await WriteFor(second, _secondKey, 1).WaitAsync(TimeSpan.FromSeconds(5));
            second.End();
        }
        finally
        {
            _releaseFirstFlush.TrySetResult();
        }
    }

    [Fact] void should_wait_to_open_the_second_owners_event() => _openingWaited.ShouldBeTrue();
    [Fact] void should_finish_the_first_owners_event_with_both_writes() => WrittenValuesFor(_firstKey).ShouldEqual([1, 2]);
    [Fact] void should_finish_the_second_owners_event_with_its_write() => WrittenValuesFor(_secondKey).ShouldEqual([1]);
}
