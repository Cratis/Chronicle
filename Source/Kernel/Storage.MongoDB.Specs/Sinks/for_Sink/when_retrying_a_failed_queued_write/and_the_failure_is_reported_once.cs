// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_retrying_a_failed_queued_write;

[Collection(MongoDBCollection.Name)]
public class and_the_failure_is_reported_once(MongoDBFixture fixture) : given.a_failed_queued_write_for_a_counter_with_children(fixture)
{
    async Task Because()
    {
        await ReportAndRetry();
        await ReadDocument();
    }

    [Fact] void should_have_lost_the_write_at_its_position() => _failures.Select(_ => _.EventSequenceNumber.Value).ShouldEqual([10UL]);
    [Fact] void should_count_every_event_once() => Total.ShouldEqual(3);
    [Fact] void should_hold_each_child_once_with_its_own_count() => Notes.ShouldEqual(["note-1: 1", "note-2: 2"]);
}
