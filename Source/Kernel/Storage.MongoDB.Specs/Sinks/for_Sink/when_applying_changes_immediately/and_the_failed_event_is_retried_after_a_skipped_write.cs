// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_the_failed_event_is_retried_after_a_skipped_write(MongoDBFixture fixture) : given.a_failing_write_queued_for_the_same_partition(fixture)
{
    SinkWriteResult _retry;

    async Task Establish()
    {
        await WriteLaterEventImmediately();
        await _collection.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", "existing"));
    }

    async Task Because()
    {
        _retry = await _sink.ApplyChangesWithResult(_queuedKey, Changes(1), 10UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        await _sink.EndBulk();
    }

    [Fact] async Task should_apply_the_retried_event() => (await Document(_queuedKey))!["count"].AsInt32.ShouldEqual(1);
    [Fact] void should_not_count_the_retry_as_superseded() => _retry.IsSuperseded.ShouldBeFalse();
}
