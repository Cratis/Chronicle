// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// Another writer has sent the batch that holds the document, so nothing is queued when the join arrives. The join must still
/// find the document.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_join_follows_a_batch_that_is_being_written(MongoDBFixture fixture) : given.a_controlled_mongo_sink(fixture)
{
    async Task Establish()
    {
        _holdFirstBatch = true;
        await _sink.ApplyChanges(_queuedKey, Changes(1), 1UL);
    }

    async Task Because()
    {
        var flushing = _sink.FlushBulk();
        await _batchStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var joining = _sink.ApplyChanges(new Key(1, ArrayIndexers.NoIndexers), JoinChanges(), 2UL);

        // Gives a join that does not wait for the batch the time to run before it.
        await Task.WhenAny(joining, Task.Delay(TimeSpan.FromMilliseconds(500)));
        _releaseBatch.SetResult();
        await joining;
        await flushing;
    }

    [Fact] async Task should_join_the_document_in_the_batch() => (await Document(_queuedKey))!.GetValue("info", new BsonDocument()).AsBsonDocument.GetValue("name", string.Empty).AsString.ShouldEqual("Joined");

    static Changeset<AppendedEvent, ExpandoObject> JoinChanges()
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.Add(new Joined(
            new ExpandoObject(),
            1,
            "count",
            ArrayIndexers.NoIndexers,
            [new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("info.name", null, "Joined")])]));
        return changeset;
    }
}
