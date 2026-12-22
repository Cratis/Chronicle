// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A writer that creates the read model between the promotion's renames must not stop the replay from being promoted, and
/// what it wrote is kept in the revert collection.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_writer_creates_the_primary_before_the_second_rename(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    const string RevertName = "things-revert";

    Exception? _error;
    string? _readModel;
    string? _reverted;
    bool _interrupted;
    Action _writer = () => { };
    string _connectionString = string.Empty;

    [Fact] public void should_not_fail() => _error.ShouldBeNull();
    [Fact] public void should_promote_the_replay() => _readModel.ShouldEqual("replayed");
    [Fact] public void should_keep_what_the_writer_wrote_in_the_revert_collection() => _reverted.ShouldEqual("written-between");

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
        await Database.DropCollectionAsync(ContainerName);
        await FirstSilo.BeginReplay(ContextRevertingTo(RevertName));
        await Write(FirstSilo, "replayed");
        using var writer = new MongoClient(_connectionString);
        var collection = writer.GetDatabase(Database.DatabaseNamespace.DatabaseName).GetCollection<BsonDocument>(ContainerName);
        _writer = () => collection.InsertOne(new BsonDocument { { "_id", "thing" }, { "version", "written-between" } });

        try
        {
            await FirstSilo.EndReplay(ContextRevertingTo(RevertName));
        }
        catch (Exception exception)
        {
            _error = exception;
        }

        _readModel = await VersionIn(ContainerName);
        _reverted = await VersionIn(RevertName);
    }
}
