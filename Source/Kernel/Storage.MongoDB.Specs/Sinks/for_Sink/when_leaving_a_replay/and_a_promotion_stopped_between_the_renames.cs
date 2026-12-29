// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_leaving_a_replay;

/// <summary>
/// A promotion that stopped after moving the read model aside has left no read model to go back to. Leaving the replay
/// must fail, because the next write would otherwise start a new read model that lacks everything handled before.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_promotion_stopped_between_the_renames(MongoDBFixture fixture) : Contract.given.an_accumulating_read_model<MongoSinkHarness>
{
    const string RevertName = $"{ContainerName}-revert";
    const string PromotingName = $"replay-{ContainerName}-promoting";

    readonly Key _heldBack = new("held-back", ArrayIndexers.NoIndexers);

    MongoSinkHarness _harness;
    Exception? _error;
    List<string> _collections;

    protected override MongoSinkHarness CreateHarness() => _harness = new() { Fixture = fixture };

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await _sink.BeginReplay(ReplayContext());
        await _sink.ApplyChanges(_heldBack, ChangesetSettingCountTo(1), 1UL);

        // What another silo leaves behind when it stops after the first of the two renames.
        await _harness.Database.RenameCollectionAsync(ContainerName, RevertName);
        await _harness.Database.GetCollection<BsonDocument>(PromotingName).InsertOneAsync(new BsonDocument("_id", "replayed"));
    }

    async Task Because()
    {
        _error = await Catch.Exception(_sink.LeaveReplay);
        _collections = await (await _harness.Database.ListCollectionNamesAsync()).ToListAsync();
    }

    [Fact] void should_fail() => _error.ShouldNotBeNull();
    [Fact] void should_not_start_a_new_read_model() => _collections.ShouldNotContain(ContainerName);
    [Fact] void should_keep_the_rebuilt_read_model() => _collections.ShouldContain(PromotingName);
    [Fact] void should_keep_the_earlier_read_model() => _collections.ShouldContain(RevertName);
}
