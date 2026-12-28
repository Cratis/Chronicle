// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_leaving_a_replay;

/// <summary>
/// A write the server rejects in the replay collection says nothing about the read model once that collection is discarded.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_failure_of_the_replay_is_returned(MongoDBFixture fixture) : Contract.given.an_accumulating_read_model<MongoSinkHarness>
{
    const string Owner = "owner";

    MongoSinkHarness _harness;
    FailedPartition[] _fromTheReplay;
    FailedPartition[] _reported;

    protected override MongoSinkHarness CreateHarness() => _harness = new() { Fixture = fixture };

    async Task Establish()
    {
        await _sink.BeginReplay(ReplayContext());
        await _harness.Database.GetCollection<BsonDocument>($"replay-{ContainerName}").Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("count"), new CreateIndexOptions { Unique = true }));
        await Write("accepted", 1UL);
        await Write("rejected", 2UL);
        _fromTheReplay = [.. await _sink.EndBulk(Owner)];
    }

    async Task Because()
    {
        await _sink.LeaveReplay(Owner);
        _sink.ReturnFailures(Owner, _fromTheReplay);
        _reported = [.. await _sink.EndBulk(Owner)];
    }

    [Fact] void should_have_drained_the_failure_from_the_replay() => _fromTheReplay.Length.ShouldEqual(1);
    [Fact] void should_not_report_it_for_the_read_model() => _reported.ShouldBeEmpty();

    async Task Write(Key partition, ulong position)
    {
        using var sinkEvent = (await _sink.BeginEvent(new ProjectionId(Owner), partition, position, sharesDocuments: true))!;
        await _sink.ApplyChangesFor(sinkEvent, partition, ChangesetSettingCountTo(1), position, SinkWriteMode.Always, immediately: false);
        sinkEvent.End();
    }
}
