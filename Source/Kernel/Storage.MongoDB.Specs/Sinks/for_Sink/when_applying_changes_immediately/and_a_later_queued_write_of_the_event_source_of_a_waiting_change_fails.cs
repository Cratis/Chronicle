// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// The change comes from the second event of the event source and is saved by the third event, which belongs to another event source.
/// The event source has already handled its second event, so it is replayed from the event that failed.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_later_queued_write_of_the_event_source_of_a_waiting_change_fails(MongoDBFixture fixture) : given.two_events_of_one_event_source(fixture)
{
    async Task Establish()
    {
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, ChangesFrom(1, 5UL), 5UL);
    }

    async Task Because() => _failures = (await _sink.ApplyChangesImmediately(_futureKey, ChangesFrom(2, 2UL), 3UL, SinkWriteMode.Always)).ToArray();

    [Fact] void should_fail_the_event_source_from_the_failed_event() => _failures.Single().EventSequenceNumber.Value.ShouldEqual(5UL);
    [Fact] async Task should_not_write_the_waiting_change() => (await Document(_futureKey)).ShouldBeNull();
}
