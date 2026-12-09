// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// The database is also open through another connection string, and neither connection can tell which deployment it
/// reaches. The removal cannot know whether that handle uses the database it would drop, so it refuses.
/// </summary>
public class and_another_connection_to_it_cannot_be_identified : mongodb_storage_connections
{
    const string DatabaseName = "shared";

    IMongoClient _other;
    IMongoDatabase _removed;
    IMongoDatabase _otherDatabase;
    Exception? _removal;
    Exception? _write;

    void Establish()
    {
        _resolutionOptions.Connection.UseHttp(new Uri("https://platform.example/connections"));
        _resolver.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope[StorageConnectionRequests.EventStore] == "a"), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://server-a:27017", DatabaseName));
        _resolver.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope[StorageConnectionRequests.EventStore] == "b"), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://server-b:27017", DatabaseName));
        var native = Substitute.For<IMongoDatabase>();
        native.DatabaseNamespace.Returns(new DatabaseNamespace(DatabaseName));
        _other = Substitute.For<IMongoClient>();
        _other.GetDatabase(DatabaseName, Arg.Any<MongoDatabaseSettings>()).Returns(native);
        native.Client.Returns(_other);
        _clientManager.Acquire(Arg.Is<MongoClientSettings>(_ => _.Servers.Any(server => server.Host == "server-b"))).Returns(_other);

        _removed = _connections.GetDatabase(StorageConnectionKind.Namespace, "a+es+acme", "a", "acme");
        _otherDatabase = _connections.GetDatabase(StorageConnectionKind.Namespace, "b+es+acme", "b", "acme");
    }

    async Task Because()
    {
        _removal = await Catch.Exception(() => _connections.Remove(_removed));
        _write = await Catch.Exception(() => _otherDatabase.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument()));
    }

    [Fact] void should_refuse_the_removal() => _removal.ShouldBeOfExactType<DatabaseDeploymentNotIdentified>();
    [Fact] void should_not_drop_the_database() => _client.DidNotReceiveWithAnyArgs().DropDatabaseAsync(default!, default);
    [Fact] void should_keep_admitting_operations_on_the_other_connection() => _write.ShouldBeNull();
}
