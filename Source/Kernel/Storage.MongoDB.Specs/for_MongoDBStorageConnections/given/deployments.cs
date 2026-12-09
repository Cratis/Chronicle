// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;

/// <summary>
/// Describes the deployment a substitute client is connected to, the way the driver's cluster monitoring would.
/// </summary>
public static class deployments
{
    /// <summary>
    /// Makes the client report a connected replica set.
    /// </summary>
    /// <param name="client">The substitute client.</param>
    /// <param name="seed">The seed the client connected through.</param>
    /// <param name="setName">The replica set name.</param>
    /// <param name="members">The members as the replica set configuration names them.</param>
    public static void ReportReplicaSet(IMongoClient client, string seed, string setName, params string[] members)
    {
        var cluster = new ClusterId();
        var endPoints = members.Select(EndPointOf).ToArray();
        var seedEndPoint = EndPointOf(seed);
        var server = new ServerDescription(
            new ServerId(cluster, seedEndPoint),
            seedEndPoint,
            canonicalEndPoint: endPoints[0],
            replicaSetConfig: new ReplicaSetConfig(endPoints, setName, endPoints[0], 1),
            state: ServerState.Connected,
            type: ServerType.ReplicaSetPrimary);
        var mongoCluster = Substitute.For<ICluster>();
        mongoCluster.Description.Returns(new ClusterDescription(cluster, false, null, ClusterType.ReplicaSet, [server]));
        client.Cluster.Returns(mongoCluster);
    }

    static DnsEndPoint EndPointOf(string hostAndPort)
    {
        var separator = hostAndPort.LastIndexOf(':');
        return new(hostAndPort[..separator], int.Parse(hostAndPort[(separator + 1)..]));
    }
}
