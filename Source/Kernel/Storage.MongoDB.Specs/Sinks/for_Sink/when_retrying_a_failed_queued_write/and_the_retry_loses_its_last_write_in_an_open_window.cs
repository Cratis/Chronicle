// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_retrying_a_failed_queued_write;

/// <summary>
/// The retry from event 10 queues events 10, 11 and 12 in a catch-up window that opened while it ran, and only event 12 is rejected.
/// </summary>
/// <remarks>
/// The flush records that failure without the token of the running retry, so it is registered here without covering the retry start.
/// </remarks>
[Collection(MongoDBCollection.Name)]
public class and_the_retry_loses_its_last_write_in_an_open_window(MongoDBFixture fixture) : given.a_failed_queued_write_for_a_counter_with_children(fixture)
{
    int _totalAfterFirstRetry;

    async Task Because()
    {
        await RetryInsideAnOpenWindowThatRejectsTheLastEvent(12UL);
        await ReadDocument();
        _totalAfterFirstRetry = Total;
        await ReportAndRetry();
        await ReadDocument();
    }

    [Fact] void should_have_lost_only_the_last_write() => _failures.Select(_ => _.EventSequenceNumber.Value).ShouldEqual([12UL]);
    [Fact] void should_have_stored_the_writes_before_it() => _totalAfterFirstRetry.ShouldEqual(3);
    [Fact] void should_count_every_event_once() => Total.ShouldEqual(4);
    [Fact] void should_hold_each_child_once_with_its_own_count() => Notes.ShouldEqual(["note-1: 1", "note-2: 3"]);
}
