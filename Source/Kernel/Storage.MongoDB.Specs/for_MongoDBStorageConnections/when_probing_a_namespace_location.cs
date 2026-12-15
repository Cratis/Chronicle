// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections;

public class when_probing_a_namespace_location : given.mongodb_storage_connections
{
    [Theory]
    [InlineData(null)]
    [InlineData("override")]
    public async Task should_only_use_a_route_without_an_explicit_database(string? database)
    {
        _resolutionOptions.Connection.UseHttp(new Uri("https://platform.example/connections"));
        ConnectionRequest? request = null;
        _resolver.Resolve(Arg.Do<ConnectionRequest>(value => request = value), Arg.Any<CancellationToken>())
            .Returns(new ResolvedConnection("mongodb://routed:27017", database));
        _clientManager.Acquire(Arg.Is<MongoClientSettings>(settings => settings.Server.Host == "routed")).Returns(_client);
        var cursor = Substitute.For<IAsyncCursor<string>>();
        cursor.Current.Returns(["store+es+orders~#2"]);
        cursor.MoveNextAsync(default).Returns(Task.FromResult(true), Task.FromResult(false), Task.FromResult(true), Task.FromResult(false));
        _client.ListDatabaseNamesAsync(Arg.Is<ListDatabaseNamesOptions>(options => options.AuthorizedDatabases == false), default).Returns(cursor);

        var names = await _connections.GetNamespaceDatabaseInventory("store", "orders");

        request!.Scope[StorageConnectionRequests.Namespace].ShouldEqual("orders");
        if (database is null) names!.ShouldContain("store+es+orders~#2");
        else names.ShouldBeNull();
    }
}
