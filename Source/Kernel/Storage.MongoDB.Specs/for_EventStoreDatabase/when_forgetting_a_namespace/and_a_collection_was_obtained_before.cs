// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreDatabase.when_forgetting_a_namespace;

/// <summary>
/// An old collection must not recreate a dropped namespace while the shared client remains live.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB server.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_collection_was_obtained_before(MongoDBFixture fixture) : Specification
{
    readonly string _prefix = $"nsforget_{Guid.NewGuid().ToString("N")[..8]}_";
    MongoClient _client;
    IMongoCollection<BsonDocument> _collection;
    Exception _error;
    string[] _databases;

    async Task Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var clientManager = Substitute.For<IMongoDBClientManager>();
        clientManager.Acquire(Arg.Any<MongoClientSettings>()).Returns(_client);
        clientManager.GetClientFor(Arg.Any<MongoClientSettings>()).Returns(_client);
        var mongoOptions = Options.Create(new MongoDBOptions { Server = fixture.ConnectionString, Database = "chronicle" });
        var storageOptions = Options.Create(new MongoDBStorageOptions { DatabaseNamePrefix = _prefix });
        var connections = new MongoDBStorageConnections(
            mongoOptions,
            new StorageConnectionResolution(WellKnownConnectionStorage.MongoDB, new ConnectionResolutionOptions(), Substitute.For<IConnectionResolverFactory>()),
            clientManager);
        var eventStoreDatabase = new EventStoreDatabase("store", clientManager, mongoOptions, storageOptions, connections);

        var namespaceDatabase = eventStoreDatabase.GetNamespaceDatabase("removed");
        _collection = namespaceDatabase.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log);
        await _collection.InsertOneAsync(new BsonDocument("_id", 0L));
        await namespaceDatabase.Drop();
        eventStoreDatabase.ForgetNamespace("removed");
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _collection.InsertOneAsync(new BsonDocument("_id", 1L)));
        _databases = await Databases();
    }

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_recreate_the_dropped_database() => _databases.ShouldBeEmpty();

    async Task<string[]> Databases() =>
        [.. (await (await _client.ListDatabaseNamesAsync()).ToListAsync()).Where(_ => _.StartsWith(_prefix, StringComparison.Ordinal))];

    async Task Destroy()
    {
        using var client = _client;
        foreach (var name in await Databases())
        {
            await client.DropDatabaseAsync(name);
        }
    }
}
