// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A writer creating the read model again after it was moved aside must not make the promotion drop anything.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_revert_name_is_taken_during_the_promotion(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    Exception? _error;
    string? _written;
    string? _reverted;
    string? _replayed;
    string? _afterANewReplay;
    bool _interrupted;
    Action _writer = () => { };
    string _connectionString = string.Empty;

    [Fact] public void should_refuse() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_keep_what_the_writer_wrote() => _written.ShouldEqual("written-between");
    [Fact] public void should_keep_the_original() => _reverted.ShouldEqual("before");
    [Fact] public void should_hand_the_replay_back() => _replayed.ShouldEqual("replayed");
    [Fact] public void should_let_a_new_replay_succeed() => _afterANewReplay.ShouldEqual("replayed-again");

    protected override IMongoClient CreateClient(string connectionString)
    {
        _connectionString = connectionString;
        var settings = MongoClientSettings.FromConnectionString(connectionString);
        settings.ClusterConfigurator = cluster => cluster.Subscribe<CommandStartedEvent>(command =>
        {
            if (!_interrupted && command.CommandName == "renameCollection" && command.Command["to"].AsString.EndsWith($".{ContainerName}", StringComparison.Ordinal))
            {
                _interrupted = true;
                _writer();
            }
        });
        return new MongoClient(settings);
    }

    protected override async Task Establish()
    {
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Write(FirstSilo, "replayed");
        using var writer = new MongoClient(_connectionString);
        var collection = writer.GetDatabase(Database.DatabaseNamespace.DatabaseName).GetCollection<BsonDocument>(ContainerName);
        _writer = () => collection.InsertOne(new BsonDocument { { "_id", "thing" }, { "version", "written-between" } });

        _error = await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        _written = await VersionIn(ContainerName);
        _reverted = await VersionIn(RevertName);
        _replayed = await VersionIn(ReplayName);

        await SecondSilo.BeginReplay(ContextRevertingTo("things-revert-again"));
        await Write(SecondSilo, "replayed-again");
        await SecondSilo.EndReplay(ContextRevertingTo("things-revert-again"));
        _afterANewReplay = await VersionIn(ContainerName);
    }
}
