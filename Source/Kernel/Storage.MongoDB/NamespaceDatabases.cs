// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Compares namespace database handles without opening event store storage or materializing a database.
/// </summary>
internal static class NamespaceDatabases
{
    /// <summary>Compares the namespace databases routed for two exact spellings.</summary>
    /// <param name="database">The MongoDB database resolver.</param>
    /// <param name="first">The first event store name.</param>
    /// <param name="second">The second event store name.</param>
    /// <param name="namespace">The namespace in both event stores.</param>
    /// <param name="logger">The logger told why the databases could not be compared.</param>
    /// <returns>The result of comparing the databases, or unknown if either cannot be verified.</returns>
    internal static async Task<NamespaceDatabaseComparison> Compare(IDatabase database, EventStoreName first, EventStoreName second, EventStoreNamespaceName @namespace, ILogger<ClusterStorage> logger)
    {
        try
        {
            // The database resolver uses exact store keys and these handles only read namespace locations. Opening the
            // event store storage instead would reuse the same case-insensitive cache entry for both spellings.
            var firstDatabase = database.GetEventStoreDatabase(first).GetNamespaceDatabase(@namespace);
            var secondDatabase = database.GetEventStoreDatabase(second).GetNamespaceDatabase(@namespace);
            var firstClient = firstDatabase.Client;
            var secondClient = secondDatabase.Client;
            var firstName = firstDatabase.GetDatabaseName();
            var secondName = secondDatabase.GetDatabaseName();
            var firstInventory = await MongoDBStorageConnections.GetDatabaseInventory(firstClient);
            var secondInventory = ReferenceEquals(firstClient, secondClient)
                ? firstInventory
                : await MongoDBStorageConnections.GetDatabaseInventory(secondClient);

            // A handle alone can reflect a guessed casing, including when the normal open fell back after a listing was refused.
            if (firstInventory?.Contains(firstName, StringComparer.Ordinal) != true ||
                secondInventory?.Contains(secondName, StringComparer.Ordinal) != true)
            {
                return NamespaceDatabaseComparison.Unknown;
            }

            if (!string.Equals(firstName, secondName, StringComparison.Ordinal))
            {
                return NamespaceDatabaseComparison.Different;
            }

            var firstCluster = firstClient.Cluster;
            var secondCluster = secondClient.Cluster;
            if (ReferenceEquals(firstClient, secondClient) || Equals(firstCluster.ClusterId, secondCluster.ClusterId))
            {
                return NamespaceDatabaseComparison.Same;
            }

            // Distinct driver clusters alone are not evidence of distinct deployments. A standalone's process id
            // identifies the actual server even when its endpoint has several names.
            if (StandaloneProcess(firstCluster) is not { } firstProcess || StandaloneProcess(secondCluster) is not { } secondProcess)
            {
                return NamespaceDatabaseComparison.Unknown;
            }

            return firstProcess == secondProcess ? NamespaceDatabaseComparison.Same : NamespaceDatabaseComparison.Different;
        }
        catch (Exception ex)
        {
            logger.NamespaceDatabasesCouldNotBeCompared(ex, first.Value, second.Value, @namespace.Value);
            return NamespaceDatabaseComparison.Unknown;
        }
    }

    static ObjectId? StandaloneProcess(ICluster cluster)
    {
        var server = cluster.Description.Servers.SingleOrDefault(server => server.State == ServerState.Connected && server.Type == ServerType.Standalone);
        return server?.TopologyVersion?.ProcessId;
    }
}
