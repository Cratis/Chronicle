// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_immediately;

[Collection(MongoDBCollection.Name)]
public class and_the_drain_fails_for_the_same_partition(MongoDBFixture fixture) : given.a_bulk_sink(fixture)
{
    SinkWriteResult _immediate;
    SinkWriteResult _retry;
    BsonDocument? _afterImmediate;

    async Task Establish()
    {
        await _sink.ApplyChanges(_queuedKey, Changes(0), 5UL);
        await _sink.FlushBulk();
        await RejectDuplicateCounts();
        await _sink.ApplyChanges(_queuedKey, Changes(1), 10UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
    }

    async Task Because()
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.SetProperties([PropertyMappers.FromEventValueProvider("info.name", _ => "Later")], ArrayIndexers.NoIndexers);
        _immediate = await _sink.ApplyChangesImmediatelyWithResult(_queuedKey, changeset, 11UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        _afterImmediate = await Document(_queuedKey);
        await _collection.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", "existing"));
        _retry = await _sink.ApplyChangesWithResult(_queuedKey, Changes(1), 10UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        await _sink.EndBulk();
    }

    [Fact] void should_report_the_failed_event() => _immediate.FailedPartitions.Single().EventSequenceNumber.Value.ShouldEqual(10UL);
    [Fact] void should_not_write_the_later_change() => _afterImmediate!.Contains("info").ShouldBeFalse();
    [Fact] async Task should_apply_the_retried_event() => (await Document(_queuedKey))!["count"].AsInt32.ShouldEqual(1);
    [Fact] void should_not_count_the_retry_as_superseded() => _retry.IsSuperseded.ShouldBeFalse();
}
