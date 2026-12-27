// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;

/// <summary>
/// A removal from all parents only reaches children that are already stored, so writes buffered before it have to be
/// stored first. Records how many of them were when the removal was sent.
/// </summary>
public class a_bulk_sink_recording_what_is_written_before_a_removal : a_sink_with_gated_bulk_writes
{
    protected int _writtenBeforeRemoval = -1;

    async Task Establish()
    {
        _collection.UpdateManyAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _writtenBeforeRemoval = _written.Count;
                return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(0, 0, null));
            });
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    protected Task RemoveChildFromAll()
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.RemoveChildFromAll("[items]", "childId", "item", ArrayIndexers.NoIndexers);
        return _sink.ApplyChanges(new Key("item", ArrayIndexers.NoIndexers), changeset, 2UL);
    }
}
