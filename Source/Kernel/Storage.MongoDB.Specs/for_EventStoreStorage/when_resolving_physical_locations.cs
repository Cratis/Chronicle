// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage;

public class when_resolving_physical_locations : Specification
{
    [Theory]
    [InlineData("orders", null, "store+es+orders", "orders")]
    [InlineData("orders~qa", null, "store+es+orders~qa", "orders~qa")]
    [InlineData("orders~main~abcdefghij", null, "store+es+orders", "orders")]
    [InlineData("orders~qa~abcdefghij", null, "store+es+orders~qa", "orders~qa")]
    [InlineData("orders", "orders~#2", "store+es+orders~#2", "orders")]
    [InlineData("orders~qa~abcdefghij", "orders~#2", "store+es+orders~#2~qa", "orders~qa")]
    public void should_open_the_resolved_database_and_keep_legacy_routes(string logical, string? storageName, string physical, string route)
    {
        var (database, connections, collection) = Create();
        ReturnLifecycle(collection, storageName);

        database.GetNamespaceDatabase(logical);

        connections.Received(1).GetDatabase(StorageConnectionKind.Namespace, physical, "store", route);
    }

    [Fact]
    public void should_refresh_the_location_of_a_scope_when_its_base_is_forgotten()
    {
        var (database, connections, collection) = Create();
        ReturnLifecycle(collection, "orders~#2");
        database.GetNamespaceDatabase("orders~qa");
        ReturnLifecycle(collection, "orders~#3");
        database.ForgetNamespace("orders");

        database.GetNamespaceDatabase("orders~qa");

        connections.Received(1).GetDatabase(StorageConnectionKind.Namespace, "store+es+orders~#3~qa", "store", "orders~qa");
    }

    [Fact]
    public async Task should_drop_the_checkpoint_database_after_current_location_has_moved()
    {
        var (database, connections, collection) = Create();
        var oldLocation = NamespaceLifecycle.Open("orders", NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with { StorageName = "orders~#2" };
        ReturnLifecycle(collection, "orders~#3");
        database.GetNamespaceDatabase("orders");
        var client = connections.GetDatabase(StorageConnectionKind.Namespace, "store+es+orders~#3", "store", "orders").Client;

        await database.AtCheckpoint(oldLocation, physical => physical.Drop(() => Task.FromResult(true)));

        await client.Received(1).DropDatabaseAsync("store+es+orders~#2");
        await client.DidNotReceive().DropDatabaseAsync("store+es+orders~#3");
    }

    static (EventStoreDatabase Database, IMongoDBStorageConnections Connections, IMongoCollection<BsonDocument> Collection) Create()
    {
        var connections = Substitute.For<IMongoDBStorageConnections>();
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.WithWriteConcern(WriteConcern.WMajority).Returns(collection);
        collection.WithReadConcern(ReadConcern.Majority).Returns(collection);
        collection.WithReadPreference(ReadPreference.Primary).Returns(collection);
        var client = Substitute.For<IMongoClient>();
        connections.GetDatabase(Arg.Any<StorageConnectionKind>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(call =>
        {
            var database = Substitute.For<IMongoDatabase>();
            database.Client.Returns(client);
            database.DatabaseNamespace.Returns(new DatabaseNamespace(call.ArgAt<string>(1)));
            database.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles).Returns(collection);
            return database;
        });
        var database = new EventStoreDatabase("store", Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), connections: connections)
        {
            ResolveNamespaceLifetimes = true
        };
        return (database, connections, collection);
    }

    static void ReturnLifecycle(IMongoCollection<BsonDocument> collection, string? storageName) =>
        collection.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
            var state = NamespaceLifecycle.Open("orders", NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with { StorageName = storageName };
            cursor.Current.Returns([NamespaceLifecycleDocument.Encode(state)]);
            cursor.MoveNextAsync(default).Returns(Task.FromResult(true), Task.FromResult(false));
            return cursor;
        });
}
