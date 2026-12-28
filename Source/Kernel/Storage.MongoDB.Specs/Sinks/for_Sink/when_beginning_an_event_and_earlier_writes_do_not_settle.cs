// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_beginning_an_event_and_earlier_writes_do_not_settle : given.a_sink_with_gated_bulk_writes
{
    Exception _error;

    protected override TimeSpan WindowWaitTimeout => TimeSpan.FromMilliseconds(100);

    async Task Establish()
    {
        await _sink.BeginBulk();
        await QueueEvent("first-owner", _firstKey, _firstKey, 1UL, 1);
    }

    async Task Because()
    {
        try
        {
            _error = await Catch.Exception(async () => await _sink.BeginEvent("second-owner", _secondKey, 2UL, sharesDocuments: true).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            _releaseFirstFlush.TrySetResult();
        }

        await _sink.FlushBulk("first-owner").WaitAsync(TimeSpan.FromSeconds(5));
        await QueueEvent("second-owner", _secondKey, _secondKey, 2UL, 1);
    }

    [Fact] void should_give_up_opening_the_event() => _error.ShouldBeOfExactType<BulkWindowLost>();
    [Fact] void should_keep_the_earlier_write() => WrittenValuesFor(_firstKey).ShouldEqual([1]);
    [Fact] void should_open_the_event_once_the_earlier_write_has_settled() => WrittenValuesFor(_secondKey).ShouldEqual([1]);
}
