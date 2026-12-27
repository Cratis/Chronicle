// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_NamespaceDatabases;

public class when_comparing_namespace_databases
{
    readonly IDatabase _database = Substitute.For<IDatabase>();

    [Theory]
    [InlineData("507f1f77bcf86cd799439011", "orders-warehouse", true, NamespaceDatabaseComparison.Same)]
    [InlineData("507f1f77bcf86cd799439012", "orders-warehouse", true, NamespaceDatabaseComparison.Different)]
    [InlineData("507f1f77bcf86cd799439011", "other-warehouse", true, NamespaceDatabaseComparison.Different)]
    [InlineData("507f1f77bcf86cd799439011", "orders-warehouse", false, NamespaceDatabaseComparison.Unknown)]
    public async Task should_compare_only_confirmed_databases(string secondProcess, string secondName, bool canList, NamespaceDatabaseComparison expected)
    {
        var first = Route("Orders", "orders-warehouse", "first.example", "507f1f77bcf86cd799439011", canList);
        var second = Route("orders", secondName, "second.example", secondProcess, true);

        (await NamespaceDatabases.Compare(_database, "Orders", "orders", "warehouse", NullLogger<ClusterStorage>.Instance)).ShouldEqual(expected);

        foreach (var client in new[] { first, second })
        {
            // An inventory is read-only; no client commands that could materialize a database should be sent.
            client.ReceivedCalls().Select(call => call.GetMethodInfo().Name).Distinct()
                .Except([nameof(IMongoClient.ListDatabaseNamesAsync), "get_Cluster"]).ShouldBeEmpty();
        }
    }

    [Theory]
    [InlineData("orders-warehouse", NamespaceDatabaseComparison.Same)]
    [InlineData("other-warehouse", NamespaceDatabaseComparison.Different)]
    public async Task should_compare_names_when_both_routes_share_a_cluster(string secondName, NamespaceDatabaseComparison expected)
    {
        var first = Route("Orders", "orders-warehouse", "first.example", "507f1f77bcf86cd799439011", true);
        var second = Route("orders", secondName, "second.example", "507f1f77bcf86cd799439012", true);
        var cluster = first.Cluster;
        second.Cluster.Returns(cluster);

        (await NamespaceDatabases.Compare(_database, "Orders", "orders", "warehouse", NullLogger<ClusterStorage>.Instance)).ShouldEqual(expected);
    }

    [Fact]
    public async Task should_find_the_same_database_when_both_spellings_open_the_same_handle()
    {
        Route("Orders", "orders-warehouse", "first.example", "507f1f77bcf86cd799439011", true);
        var opened = _database.GetEventStoreDatabase("Orders").GetNamespaceDatabase("warehouse");
        _database.GetEventStoreDatabase("orders").GetNamespaceDatabase("warehouse").Returns(opened);

        (await NamespaceDatabases.Compare(_database, "Orders", "orders", "warehouse", NullLogger<ClusterStorage>.Instance)).ShouldEqual(NamespaceDatabaseComparison.Same);
    }

    [Fact]
    public async Task should_return_unknown_if_opening_a_route_fails()
    {
        _database.GetEventStoreDatabase("Orders").Returns(_ => throw new InvalidOperationException());

        (await NamespaceDatabases.Compare(_database, "Orders", "orders", "warehouse", NullLogger<ClusterStorage>.Instance)).ShouldEqual(NamespaceDatabaseComparison.Unknown);
    }

    IMongoClient Route(string store, string physicalName, string host, string process, bool canList)
    {
        var client = Substitute.For<IMongoClient>();
        var cluster = Substitute.For<ICluster>();
        var clusterId = new ClusterId();
        var endpoint = new DnsEndPoint(host, 27017);
        var server = new ServerDescription(
            new ServerId(clusterId, endpoint),
            endpoint,
            state: ServerState.Connected,
            topologyVersion: new TopologyVersion(ObjectId.Parse(process), 0),
            type: ServerType.Standalone);
        cluster.ClusterId.Returns(clusterId);
        cluster.Description.Returns(new ClusterDescription(clusterId, false, null, ClusterType.Standalone, [server]));
        client.Cluster.Returns(cluster);

        if (canList)
        {
            var cursor = Substitute.For<IAsyncCursor<string>>();
            cursor.Current.Returns([physicalName]);
            cursor.MoveNextAsync(default).Returns(Task.FromResult(true), Task.FromResult(false));
            client.ListDatabaseNamesAsync(Arg.Is<ListDatabaseNamesOptions>(options => options.AuthorizedDatabases == false), default).Returns(cursor);
        }
        else
        {
            var refusal = new MongoCommandException(
                new ConnectionId(new ServerId(clusterId, endpoint)),
                "Unauthorized",
                new BsonDocument("listDatabases", 1),
                new BsonDocument { { "ok", 0 }, { "code", 13 } });
            client.ListDatabaseNamesAsync(Arg.Any<ListDatabaseNamesOptions>(), default).Returns(Task.FromException<IAsyncCursor<string>>(refusal));
        }

        var @namespace = Substitute.For<IEventStoreNamespaceDatabase>();
        @namespace.Client.Returns(client);
        @namespace.GetDatabaseName().Returns(physicalName);
        _database.GetEventStoreDatabase(store).GetNamespaceDatabase("warehouse").Returns(@namespace);
        return client;
    }
}
