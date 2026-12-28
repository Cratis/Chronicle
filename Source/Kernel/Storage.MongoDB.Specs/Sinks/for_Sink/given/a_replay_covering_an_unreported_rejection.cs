// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;

/// <summary>
/// The server rejects a live write of one projection while another projection flushes, so nobody has reported it yet.
/// A replay then handles the rejected partition again from an earlier event, in the replay collection.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
public abstract class a_replay_covering_an_unreported_rejection(MongoDBFixture fixture) : Contract.given.an_accumulating_read_model<MongoSinkHarness>
{
    protected const string AnotherOwner = "another-owner";
    protected const string Owner = "owner";
    protected const ulong RejectedPosition = 8UL;

    readonly Key _accepted = "accepted";
    readonly Key _rejected = "rejected";

    MongoSinkHarness _harness;

    protected override MongoSinkHarness CreateHarness() => _harness = new() { Fixture = fixture };

    async Task Establish()
    {
        await _harness.Database.GetCollection<BsonDocument>(ContainerName).Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("count"), new CreateIndexOptions { Unique = true }));
        await _sink.BeginBulk();
        await Write(_accepted, 2UL, count: 1);
        await Write(_rejected, RejectedPosition, count: 1);
        await _sink.FlushBulk(AnotherOwner);
        await _sink.BeginReplay(ReplayContext());
        await Write(_rejected, 1UL, count: 5);
    }

    protected async Task<ulong[]> DrainPositions() =>
        (await _sink.EndBulk(Owner)).Select(failure => failure.EventSequenceNumber.Value).ToArray();

    async Task Write(Key partition, ulong position, int count)
    {
        using var sinkEvent = (await _sink.BeginEvent(new ProjectionId(Owner), partition, position, sharesDocuments: true))!;
        await _sink.ApplyChangesFor(sinkEvent, partition, ChangesetSettingCountTo(count), position, SinkWriteMode.Always, immediately: false);
        sinkEvent.End();
    }
}
