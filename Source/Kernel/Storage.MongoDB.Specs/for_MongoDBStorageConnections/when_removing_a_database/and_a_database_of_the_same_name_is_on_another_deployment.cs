// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// Two event stores resolve to databases of the same name on different replica sets, even sharing a set name; removing
/// one leaves the other alone.
/// </summary>
public class and_a_database_of_the_same_name_is_on_another_deployment : mongodb_storage_connections
{
    IMongoClient _otherClient;
    IMongoDatabase _removed;
    IMongoDatabase _other;
    Exception? _error;

    void Establish()
    {
        _resolutionOptions.Connection.UseHttp(new Uri("https://platform.example/connections"));
        _resolver.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope[StorageConnectionRequests.EventStore] == "a"), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://server-a:27017", "shared"));
        _resolver.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope[StorageConnectionRequests.EventStore] == "b"), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://server-b:27017", "shared"));
        var native = Substitute.For<IMongoDatabase>();
        native.DatabaseNamespace.Returns(new DatabaseNamespace("shared"));
        _otherClient = Substitute.For<IMongoClient>();
        _otherClient.GetDatabase("shared", Arg.Any<MongoDatabaseSettings>()).Returns(native);
        native.Client.Returns(_otherClient);
        _clientManager.Acquire(Arg.Is<MongoClientSettings>(_ => _.Servers.Any(server => server.Host == "server-b"))).Returns(_otherClient);
        deployments.ReportReplicaSet(_client, "server-a:27017", "rs0", "server-a:27017");
        deployments.ReportReplicaSet(_otherClient, "server-b:27017", "rs0", "server-b:27017");

        _removed = _connections.GetDatabase(StorageConnectionKind.Namespace, "a+es+acme", "a", "acme");
        _other = _connections.GetDatabase(StorageConnectionKind.Namespace, "b+es+acme", "b", "acme");
    }

    async Task Because()
    {
        await _connections.Remove(_removed);
        _error = await Catch.Exception(() => _other.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument()));
    }

    [Fact] void should_keep_admitting_operations_on_the_other_deployment() => _error.ShouldBeNull();
}
