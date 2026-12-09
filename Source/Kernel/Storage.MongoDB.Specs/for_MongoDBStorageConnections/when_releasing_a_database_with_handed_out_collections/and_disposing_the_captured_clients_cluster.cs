// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_handed_out_collections;

public class and_disposing_the_captured_clients_cluster : mongodb_storage_connections
{
    IMongoDatabase _origin;
    IMongoClient _originClient;
    IMongoClient _siblingClient;
    Exception? _siblingError;
    Exception? _releasedClusterError;

    void Establish()
    {
        var disposed = false;
        var cluster = Substitute.For<ICluster>();
        cluster.When(_ => _.Dispose()).Do(_ => disposed = true);
        _client.Cluster.Returns(cluster);
        _client.ListDatabaseNames().Returns(_ => disposed
            ? throw new ObjectDisposedException(nameof(ICluster))
            : Substitute.For<IAsyncCursor<string>>());
        _origin = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        _originClient = _origin.Client;
        _siblingClient = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+other", "orders", "other").Client;
    }

    void Because()
    {
        using (var cluster = _originClient.Cluster)
        {
            _connections.Release(_origin);
        }
        _siblingError = Catch.Exception(() => _siblingClient.ListDatabaseNames().Dispose());
        _releasedClusterError = Catch.Exception(() => _ = _originClient.Cluster);
    }

    [Fact] void should_leave_the_sibling_client_usable() => _siblingError.ShouldBeNull();
    [Fact] void should_reject_cluster_access_after_release() => _releasedClusterError.ShouldBeOfExactType<ObjectDisposedException>();
}
