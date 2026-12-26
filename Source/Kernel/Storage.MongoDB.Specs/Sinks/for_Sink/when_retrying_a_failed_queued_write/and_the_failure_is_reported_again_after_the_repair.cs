// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_retrying_a_failed_queued_write;

/// <summary>
/// The same failure reaches the observer a second time, after the retry of the first report has repaired the document.
/// </summary>
/// <remarks>
/// Nothing reports a failure twice today. The second report stands for a failure that stays pending until its report is acknowledged,
/// when the first report was recorded but the acknowledgement was lost.
/// </remarks>
[Collection(MongoDBCollection.Name)]
public class and_the_failure_is_reported_again_after_the_repair(MongoDBFixture fixture) : given.a_failed_queued_write_for_a_counter_with_children(fixture)
{
    async Task Because()
    {
        await ReportAndRetry();
        await ReportAndRetry();
        await ReadDocument();
    }

    [Fact] void should_have_lost_the_write_at_its_position() => _failures.Select(_ => _.EventSequenceNumber.Value).ShouldEqual([10UL]);
    [Fact] void should_count_every_event_once() => Total.ShouldEqual(3);
    [Fact] void should_hold_each_child_once_with_its_own_count() => Notes.ShouldEqual(["note-1: 1", "note-2: 2"]);
}
