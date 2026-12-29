// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_ending_a_replay;

/// <summary>
/// A replay that another silo claims while this one looks for documents in it is not an empty replay.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class and_another_silo_claims_it_while_it_is_examined(MongoDBFixture fixture) : given.two_silos_sharing_a_database(fixture)
{
    Action? _claim;
    string _connectionString = string.Empty;
    Exception? _error;
    string? _readModel;
    IReadOnlyList<string> _collections = [];

    [Fact] public void should_not_report_the_replay_as_promoted() => _error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
    [Fact] public void should_keep_the_read_model() => _readModel.ShouldEqual("before");
    [Fact] public void should_leave_the_replay_to_the_silo_that_claimed_it() => _collections.ShouldContain(PromotingName);

    protected override IMongoClient CreateClient(string connectionString)
    {
        _connectionString = connectionString;
        var settings = MongoClientSettings.FromConnectionString(connectionString);
        settings.ClusterConfigurator = cluster => cluster.Subscribe<CommandStartedEvent>(command =>
        {
            if (command.CommandName == "find" && command.Command["find"].AsString == ReplayName)
            {
                Interlocked.Exchange(ref _claim, null)?.Invoke();
            }
        });
        return new MongoClient(settings);
    }

    protected override async Task Establish()
    {
        await FirstSilo.BeginReplay(ContextRevertingTo("things-revert"));
        await Write(FirstSilo, "replayed");
        using var other = new MongoClient(_connectionString);
        var database = other.GetDatabase(Database.DatabaseNamespace.DatabaseName);
        _claim = () => database.RenameCollection(ReplayName, PromotingName);

        _error = await Catch.Exception(() => FirstSilo.EndReplay(ContextRevertingTo("things-revert")));
        _readModel = await VersionIn(ContainerName);
        _collections = await CollectionNames();
    }
}
