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
/// A rehearsal of a namespace keeps its collections in the namespace's database, named with its suffix, and dropping
/// it drops only those.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB server.</param>
[Collection(MongoDBCollection.Name)]
public class when_working_in_a_rehearsal(MongoDBFixture fixture) : Specification
{
    readonly string _prefix = $"rehearsal_{Guid.NewGuid().ToString("N")[..8]}_";
    MongoClient _client;
    EventStoreNamespaceDatabase _main;
    EventStoreNamespaceDatabase _rehearsal;
    string[] _databases;
    string[] _collectionsBefore;
    string[] _collectionsAfter;
    string[] _listedByRehearsal;
    long _mainEvents;
    bool _hadOwnDataBeforeDrop;
    bool _hasOwnDataAfterDrop;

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
    }

    async Task Because()
    {
        await _main.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).InsertOneAsync(new BsonDocument("_id", 0L));
        await _rehearsal.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).InsertManyAsync([new BsonDocument("_id", 0L), new BsonDocument("_id", 1L)]);
        await _rehearsal.GetCollection<BsonDocument>(WellKnownCollectionNames.Observers).InsertOneAsync(new BsonDocument("_id", "observer"));

        _databases = [.. (await (await _client.ListDatabaseNamesAsync()).ToListAsync()).Where(_ => _.StartsWith(_prefix, StringComparison.Ordinal))];
        _collectionsBefore = await CollectionsOfTheNamespace();
        _listedByRehearsal = [.. await (await _rehearsal.GetCollection<BsonDocument>(WellKnownCollectionNames.Observers).Database.ListCollectionNamesAsync()).ToListAsync()];
        _hadOwnDataBeforeDrop = await _rehearsal.HasOwnDatabase();

        await _rehearsal.Drop();

        _collectionsAfter = await CollectionsOfTheNamespace();
        _mainEvents = await _main.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
        _hasOwnDataAfterDrop = await new EventStoreNamespaceDatabase(
            "orders",
            BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace,
            CreateClientManager(),
            Options.Create(new MongoDBOptions { Server = fixture.ConnectionString }),
            Options.Create(new MongoDBStorageOptions { DatabaseNamePrefix = _prefix })).HasOwnDatabase();
    }

    [Fact] void should_create_no_database_for_the_rehearsal() => _databases.ShouldContainOnly($"{_prefix}orders+es+tenant-a");
    [Fact] void should_keep_the_rehearsal_s_events_in_a_suffixed_collection() => _collectionsBefore.ShouldContain($"{WellKnownCollectionNames.EventLog}~staging");
    [Fact] void should_keep_the_rehearsal_s_observers_in_a_suffixed_collection() => _collectionsBefore.ShouldContain($"{WellKnownCollectionNames.Observers}~staging");
    [Fact] void should_list_only_the_rehearsal_s_collections_by_main_s_names() => _listedByRehearsal.ShouldContainOnly(WellKnownCollectionNames.EventLog, WellKnownCollectionNames.Observers);
    [Fact] void should_have_data_of_its_own_before_the_drop() => _hadOwnDataBeforeDrop.ShouldBeTrue();
    [Fact] void should_drop_only_the_rehearsal_s_collections() => _collectionsAfter.ShouldContainOnly(WellKnownCollectionNames.EventLog);
    [Fact] void should_keep_main_s_events() => _mainEvents.ShouldEqual(1L);
    [Fact] void should_have_no_data_of_its_own_after_the_drop() => _hasOwnDataAfterDrop.ShouldBeFalse();

    async Task<string[]> CollectionsOfTheNamespace() =>
        [.. await (await _client.GetDatabase($"{_prefix}orders+es+tenant-a").ListCollectionNamesAsync()).ToListAsync()];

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
