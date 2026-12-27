// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_leaving_a_replay;

/// <summary>
/// When a writer created the read model anew while the earlier one was moved aside, there is no complete read model to
/// go back to, so the replay cannot be left.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_writer_created_the_read_model_anew(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    Exception? _error;
    Exception? _whileANewReplayRuns;
    Exception? _afterANewReplay;
    string? _reverted;
    bool _interrupted;
    Action _writer = () => { };
    string _connectionString = string.Empty;

    [Fact] public void should_refuse() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_keep_the_earlier_read_model() => _reverted.ShouldEqual("before");
    [Fact] public void should_refuse_while_a_new_replay_is_not_promoted() => _whileANewReplayRuns.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_allow_leaving_after_a_new_replay_is_promoted() => _afterANewReplay.ShouldBeNull();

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

        await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));

        // Ending it again finds the writer's collection, which must not be taken for the read model from before the replay.
        await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo(RevertName)));
        _error = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);
        _reverted = await VersionIn(RevertName);

        // Beginning a new replay does not make the writer's collection complete; promoting it does.
        await FirstSilo.BeginReplay(ContextRevertingTo("things-revert-again"));
        _whileANewReplayRuns = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);
        await Write(FirstSilo, "replayed-again");
        await FirstSilo.EndReplay(ContextRevertingTo("things-revert-again"));
        _afterANewReplay = await Catch.Exception(FirstSilo.EnsureReadModelIsInPlace);
    }
}
