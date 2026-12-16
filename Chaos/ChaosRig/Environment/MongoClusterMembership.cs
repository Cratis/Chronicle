// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Reads actual Orleans membership, independently of kernel HTTP readiness.
/// </summary>
internal static class MongoClusterMembership
{
    /// <summary>The Chronicle main database used by WithMongoDB for membership.</summary>
    const string DatabaseName = "chronicle+main";
    const string CollectionName = "OrleansMembershipV3";

    /// <summary>Orleans.Runtime.SiloStatus.Active, stored as an integer.</summary>
    const int ActiveStatus = 3;

    /// <summary>Orleans.Runtime.SiloStatus.Dead, stored as an integer.</summary>
    const int DeadStatus = 6;

    /// <summary>Waits for the two expected advertised endpoints to join one cluster.</summary>
    /// <param name="connection">The shared run database connection.</param>
    /// <param name="clusterId">The expected Orleans cluster identity.</param>
    /// <param name="addresses">The two containers' addresses on the run network.</param>
    /// <param name="cancellation">The outer setup deadline.</param>
    /// <returns>The membership convergence task.</returns>
    /// <exception cref="TimeoutException">The kernels did not appear as one active pair within the membership deadline.</exception>
    internal static async Task WaitForPair(string connection, string clusterId, (IPAddress First, IPAddress Second) addresses, CancellationToken cancellation)
    {
        using var client = new MongoClient(connection);
        var collection = client.GetDatabase(DatabaseName).GetCollection<BsonDocument>(CollectionName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        var firstEndpoint = new IPEndPoint(addresses.First, DockerClusterKernel.SiloPort);
        var secondEndpoint = new IPEndPoint(addresses.Second, DockerClusterKernel.SiloPort);
        try
        {
            while (true)
            {
                var active = await ReadActive(collection, deadline.Token);
                if (ClusterMembership.IsOneCluster(clusterId, firstEndpoint, secondEndpoint, active)) return;
                await Task.Delay(TimeSpan.FromMilliseconds(250), deadline.Token);
            }
        }
        catch (OperationCanceledException exception) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("Both kernels were ready, but MongoDB membership did not show both active in the same run cluster.", exception);
        }
    }

    /// <summary>Reads current observations from the shared local backend.</summary>
    /// <param name="connection">The shared run database connection.</param>
    /// <param name="cancellation">The observation deadline.</param>
    /// <returns>The current active silo observations.</returns>
    internal static async Task<ClusterMembership[]> ReadActive(string connection, CancellationToken cancellation)
    {
        using var client = new MongoClient(connection);
        return await ReadActive(client.GetDatabase(DatabaseName).GetCollection<BsonDocument>(CollectionName), cancellation);
    }

    /// <summary>
    /// Checks retained membership rows for a silo declared dead in this fresh run cluster.
    /// </summary>
    /// <param name="connection">The shared run database connection.</param>
    /// <param name="clusterId">The run cluster identity.</param>
    /// <param name="cancellation">The observation deadline.</param>
    /// <returns>Whether a retained row records a death.</returns>
    internal static async Task<bool> HasDeadMember(string connection, string clusterId, CancellationToken cancellation)
    {
        using var client = new MongoClient(connection);
        var collection = client.GetDatabase(DatabaseName).GetCollection<BsonDocument>(CollectionName);
        var filter = Builders<BsonDocument>.Filter;
        var inCluster = filter.Eq("deploymentId", clusterId) | filter.Eq("DeploymentId", clusterId);
        var dead = filter.Eq("status", DeadStatus) | filter.Eq("Status", DeadStatus);
        return await collection.Find(inCluster & dead).AnyAsync(cancellation);
    }

    static async Task<ClusterMembership[]> ReadActive(IMongoCollection<BsonDocument> collection, CancellationToken cancellation)
    {
        // The provider's DeploymentId is ClusterId. Arc's BSON convention can camel-case the provider's fields.
        // Do not filter by deployment id: a split topology must not look like a successful membership read.
        var status = Builders<BsonDocument>.Filter;
        var filter = status.Eq("status", ActiveStatus) | status.Eq("Status", ActiveStatus);
        var rows = await collection.Find(filter).ToListAsync(cancellation);
        return rows.Select(row => new ClusterMembership(
            ReadField(row, "deploymentId", "DeploymentId"),
            IPEndPoint.Parse(ReadField(row, "siloAddress", "SiloAddress").Split('@', 2)[0]))).ToArray();
    }

    static string ReadField(BsonDocument row, string field, string providerField) =>
        (row.TryGetValue(field, out var value) ? value : row[providerField]).AsString;
}
