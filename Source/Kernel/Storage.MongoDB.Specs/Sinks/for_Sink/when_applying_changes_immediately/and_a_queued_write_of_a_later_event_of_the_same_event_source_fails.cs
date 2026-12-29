// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// The immediate write is skipped, so the event source has to be replayed from the skipped event and not from the later one that failed.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_queued_write_of_a_later_event_of_the_same_event_source_fails(MongoDBFixture fixture) : given.two_events_of_one_event_source(fixture)
{
    async Task Establish()
    {
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, ChangesFrom(1, 5UL), 5UL);
    }

    async Task Because() => _failures = (await _sink.ApplyChangesImmediately(_futureKey, ChangesFrom(2, 3UL), 3UL, SinkWriteMode.Always)).ToArray();

    [Fact] void should_fail_the_event_source_from_the_skipped_event() => _failures.Single().EventSequenceNumber.Value.ShouldEqual(3UL);
    [Fact] async Task should_leave_the_skipped_event_to_the_replay() => (await Document(_futureKey)).ShouldBeNull();
}
