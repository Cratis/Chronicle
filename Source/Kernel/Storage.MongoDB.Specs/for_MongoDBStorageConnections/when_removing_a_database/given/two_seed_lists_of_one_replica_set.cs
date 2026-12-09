// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;

/// <summary>
/// Event store 'a' reaches database 'shared' through seed 'mongo-1', event store 'b' through the alias
/// 'mongo-1.internal'; both are the same replica set. Inserts through the alias stay pending until the spec completes them.
/// </summary>
public class two_seed_lists_of_one_replica_set : mongodb_storage_connections
{
    protected const string DatabaseName = "shared";

    protected IMongoClient _alias;
    protected TaskCompletionSource _write;
    protected IMongoDatabase _throughSeed;
    protected IMongoDatabase _throughAlias;

    protected int Drops => _client.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IMongoClient.DropDatabaseAsync));

    void Establish()
    {
        _resolutionOptions.Connection.UseHttp(new Uri("https://platform.example/connections"));
        _resolver.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope[StorageConnectionRequests.EventStore] == "a"), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://mongo-1:27017", DatabaseName));
        _resolver.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope[StorageConnectionRequests.EventStore] == "b"), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://mongo-1.internal:27017", DatabaseName));

        _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var events = Substitute.For<IMongoCollection<BsonDocument>>();
        events.InsertOneAsync(Arg.Any<BsonDocument>(), Arg.Any<InsertOneOptions>(), Arg.Any<CancellationToken>()).Returns(_write.Task);
        _alias = Substitute.For<IMongoClient>();
        _alias.GetDatabase(DatabaseName, Arg.Any<MongoDatabaseSettings>()).Returns(_ =>
        {
            var native = Substitute.For<IMongoDatabase>();
            native.DatabaseNamespace.Returns(new DatabaseNamespace(DatabaseName));
            native.GetCollection<BsonDocument>("events", Arg.Any<MongoCollectionSettings>()).Returns(events);
            native.Client.Returns(_alias);
            return native;
        });
        _clientManager.Acquire(Arg.Is<MongoClientSettings>(_ => _.Servers.Any(server => server.Host == "mongo-1.internal"))).Returns(_alias);

        deployments.ReportReplicaSet(_client, "mongo-1:27017", "rs0", "mongo-1:27017", "mongo-2:27017");
        deployments.ReportReplicaSet(_alias, "mongo-1.internal:27017", "rs0", "mongo-1:27017", "mongo-2:27017");

        _throughSeed = _connections.GetDatabase(StorageConnectionKind.Namespace, "a+es+acme", "a", "acme");
        _throughAlias = _connections.GetDatabase(StorageConnectionKind.Namespace, "b+es+acme", "b", "acme");
    }
}
