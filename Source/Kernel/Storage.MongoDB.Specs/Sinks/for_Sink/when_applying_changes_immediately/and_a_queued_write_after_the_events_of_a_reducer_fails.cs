// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// The reducer folds events 10 to 12 into one immediate write, which is skipped because the queued write of event 13 fails.
/// All three events are missing from the read model, so the event source has to be replayed from the first of them.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_queued_write_after_the_events_of_a_reducer_fails(MongoDBFixture fixture) : given.two_events_of_one_event_source(fixture)
{
    protected override ReadModelObserverType ObserverType => ReadModelObserverType.Reducer;

    async Task Establish()
    {
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, ChangesFrom(1, 13UL), 13UL);
    }

    async Task Because() => _failures = (await _sink.ApplyChangesImmediately(_futureKey, ChangesFrom(2, 10UL), 12UL, SinkWriteMode.Always)).ToArray();

    [Fact] void should_fail_the_event_source_from_the_first_event_of_the_fold() => _failures.Single().EventSequenceNumber.Value.ShouldEqual(10UL);
    [Fact] async Task should_leave_the_events_to_the_replay() => (await Document(_futureKey)).ShouldBeNull();
}
