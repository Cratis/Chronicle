// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

/// <summary>
/// Both events count in the same read model instance, so an event that is written before the replay is counted twice.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/> the specification runs against.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_events_are_replayed_after_a_queued_write_failed(MongoDBFixture fixture) : given.two_events_of_one_event_source(fixture)
{
    readonly Key _counterKey = new("counter", ArrayIndexers.NoIndexers);

    async Task Establish()
    {
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_counterKey, await CountOneMore(), 1UL);
        await _sink.ApplyChangesImmediately(_counterKey, await CountOneMore(), 2UL, SinkWriteMode.Always);
        await _sink.EndBulk();
        await _collection.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", "existing"));
    }

    async Task Because()
    {
        for (var sequenceNumber = 1UL; sequenceNumber <= 2UL; sequenceNumber++)
        {
            await _sink.ApplyChanges(_counterKey, await CountOneMore(), sequenceNumber);
        }
    }

    [Fact] async Task should_count_each_event_once() => (await Document(_counterKey))!["count"].AsInt32.ShouldEqual(2);

    async Task<IChangeset<AppendedEvent, ExpandoObject>> CountOneMore()
    {
        var state = await _sink.FindOrDefault(_counterKey) as IDictionary<string, object?>;
        return ChangesFrom(state?.TryGetValue("count", out var count) == true ? Convert.ToInt32(count) + 1 : 1);
    }
}
