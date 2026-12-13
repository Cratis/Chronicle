// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceDatabase;

/// <summary>
/// A rehearsal of a namespace has an event store database of its own, where a branch of the rehearsal keeps suffixed
/// collections. Dropping the branch drops only those; dropping the rehearsal drops its database.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB server.</param>
[Collection(MongoDBCollection.Name)]
public class when_working_in_a_rehearsal(MongoDBFixture fixture) : Specification
{
    static readonly BranchScope _branchScope = BranchScope.ForBranch("tenant-a", "Staging", "run-1");
    readonly string _prefix = $"rehearsal_{Guid.NewGuid().ToString("N")[..8]}_";
    MongoClient _client;
    EventStoreNamespaceDatabase _main;
    EventStoreNamespaceDatabase _rehearsal;
    EventStoreNamespaceDatabase _branch;
    string[] _databases;
    string[] _mainCollections;
    string[] _rehearsalCollections;
    string[] _rehearsalCollectionsAfterBranchDrop;
    string[] _listedByBranch;
    string[] _databasesAfterDrop;
    long _mainEvents;
    long _rehearsalEventsAfterBranchDrop;
    bool _hadOwnDataBeforeDrop;
    bool _hasOwnDataAfterDrop;

    string MainDatabase => $"{_prefix}orders+es+tenant-a";
    string RehearsalDatabase => $"{_prefix}orders+es+tenant-a~staging";
    string BranchSuffix => _branchScope.Branch.Value;

    void Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var clientManager = Substitute.For<IMongoDBClientManager>();
        clientManager.GetClientFor(Arg.Any<MongoClientSettings>()).Returns(_client);
        clientManager.Acquire(Arg.Any<MongoClientSettings>()).Returns(_client);
        var mongoOptions = Options.Create(new MongoDBOptions { Server = fixture.ConnectionString, Database = "chronicle" });
        var storageOptions = Options.Create(new MongoDBStorageOptions { DatabaseNamePrefix = _prefix });
        var connections = new MongoDBStorageConnections(
            mongoOptions,
            new StorageConnectionResolution(WellKnownConnectionStorage.MongoDB, new ConnectionResolutionOptions(), Substitute.For<IConnectionResolverFactory>()),
            clientManager);

        _main = new("orders", "tenant-a", clientManager, mongoOptions, storageOptions, connections);
        _rehearsal = new("orders", BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace, clientManager, mongoOptions, storageOptions, connections);
        _branch = new("orders", _branchScope.ScopedNamespace, clientManager, mongoOptions, storageOptions, connections);
    }

    async Task Because()
    {
        await _main.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).InsertOneAsync(new BsonDocument("_id", 0L));
        await _rehearsal.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).InsertManyAsync([new BsonDocument("_id", 0L), new BsonDocument("_id", 1L)]);
        await _rehearsal.GetCollection<BsonDocument>(WellKnownCollectionNames.Observers).InsertOneAsync(new BsonDocument("_id", "observer"));
        await _branch.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).InsertOneAsync(new BsonDocument("_id", 2L));
        await _branch.GetCollection<BsonDocument>(WellKnownCollectionNames.Observers).InsertOneAsync(new BsonDocument("_id", "observer"));

        _databases = await Databases();
        _mainCollections = await CollectionsOf(MainDatabase);
        _rehearsalCollections = await CollectionsOf(RehearsalDatabase);
        _listedByBranch = [.. await (await _branch.GetCollection<BsonDocument>(WellKnownCollectionNames.Observers).Database.ListCollectionNamesAsync()).ToListAsync()];
        _hadOwnDataBeforeDrop = await _rehearsal.HasOwnDatabase();

        await _branch.Drop();
        _rehearsalCollectionsAfterBranchDrop = await CollectionsOf(RehearsalDatabase);
        _rehearsalEventsAfterBranchDrop = await _rehearsal.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);

        await _rehearsal.Drop();

        _databasesAfterDrop = await Databases();
        _mainEvents = await _main.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
        _hasOwnDataAfterDrop = await new EventStoreNamespaceDatabase(
            "orders",
            BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace,
            CreateClientManager(),
            Options.Create(new MongoDBOptions { Server = fixture.ConnectionString }),
            Options.Create(new MongoDBStorageOptions { DatabaseNamePrefix = _prefix })).HasOwnDatabase();
    }

    [Fact] void should_give_the_rehearsal_a_database_of_its_own() => _databases.ShouldContainOnly(MainDatabase, RehearsalDatabase);
    [Fact] void should_keep_nothing_of_the_rehearsal_in_the_namespace_s_database() => _mainCollections.ShouldContainOnly(WellKnownCollectionNames.EventLog);
    [Fact] void should_keep_the_rehearsal_s_events_and_observers_under_main_s_names() => _rehearsalCollections.ShouldContain(WellKnownCollectionNames.EventLog, WellKnownCollectionNames.Observers);
    [Fact] void should_keep_a_branch_of_the_rehearsal_in_suffixed_collections_of_the_rehearsal_s_database() => _rehearsalCollections.ShouldContain($"{WellKnownCollectionNames.EventLog}~{BranchSuffix}", $"{WellKnownCollectionNames.Observers}~{BranchSuffix}");
    [Fact] void should_list_only_the_branch_s_collections_by_main_s_names() => _listedByBranch.ShouldContainOnly(WellKnownCollectionNames.EventLog, WellKnownCollectionNames.Observers);
    [Fact] void should_have_data_of_its_own_before_the_drop() => _hadOwnDataBeforeDrop.ShouldBeTrue();
    [Fact] void should_drop_only_the_branch_s_collections_when_dropping_the_branch() => _rehearsalCollectionsAfterBranchDrop.ShouldContainOnly(WellKnownCollectionNames.EventLog, WellKnownCollectionNames.Observers);
    [Fact] void should_keep_the_rehearsal_s_events_when_dropping_the_branch() => _rehearsalEventsAfterBranchDrop.ShouldEqual(2L);
    [Fact] void should_drop_the_rehearsal_s_database() => _databasesAfterDrop.ShouldContainOnly(MainDatabase);
    [Fact] void should_keep_main_s_events() => _mainEvents.ShouldEqual(1L);
    [Fact] void should_have_no_data_of_its_own_after_the_drop() => _hasOwnDataAfterDrop.ShouldBeFalse();

    async Task<string[]> Databases() =>
        [.. (await (await _client.ListDatabaseNamesAsync()).ToListAsync()).Where(_ => _.StartsWith(_prefix, StringComparison.Ordinal))];

    async Task<string[]> CollectionsOf(string database) =>
        [.. await (await _client.GetDatabase(database).ListCollectionNamesAsync()).ToListAsync()];

    IMongoDBClientManager CreateClientManager()
    {
        var manager = Substitute.For<IMongoDBClientManager>();
        manager.GetClientFor(Arg.Any<MongoClientSettings>()).Returns(_client);
        return manager;
    }

    async Task Destroy()
    {
        foreach (var name in await (await _client.ListDatabaseNamesAsync()).ToListAsync())
        {
            if (name.StartsWith(_prefix, StringComparison.Ordinal))
            {
                await _client.DropDatabaseAsync(name);
            }
        }
    }
}
