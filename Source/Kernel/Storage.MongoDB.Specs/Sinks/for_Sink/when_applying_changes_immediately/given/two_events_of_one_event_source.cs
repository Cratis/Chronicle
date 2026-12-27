// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately.given;

/// <summary>
/// The first event of an event source is buffered for one read model instance and its second event is written immediately to another.
/// The observer replays the event source from the first event it is told has failed.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
public class two_events_of_one_event_source(MongoDBFixture fixture) : a_controlled_mongo_sink(fixture)
{
    protected readonly EventSourceId _eventSourceId = "one-source";
    protected FailedPartition[] _failures;
    protected FailedPartition[] _remainingFailures;

    protected Task BufferTheFirstEvent() => _sink.ApplyChanges(_queuedKey, ChangesFrom(1), 1UL);

    protected async Task WriteTheSecondEventImmediately()
    {
        _failures = (await _sink.ApplyChangesImmediately(_futureKey, ChangesFrom(2), 2UL, SinkWriteMode.Always)).ToArray();
        _remainingFailures = (await _sink.EndBulk()).ToArray();
    }

    protected Changeset<AppendedEvent, ExpandoObject> ChangesFrom(int count, ulong sequenceNumber = 0UL)
    {
        var @event = new AppendedEvent(EventContext.EmptyWithEventSourceId(_eventSourceId) with { SequenceNumber = sequenceNumber }, new ExpandoObject());
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), @event, new ExpandoObject());
        changeset.SetProperties([PropertyMappers.FromEventValueProvider("count", _ => count)], ArrayIndexers.NoIndexers);
        return changeset;
    }
}
