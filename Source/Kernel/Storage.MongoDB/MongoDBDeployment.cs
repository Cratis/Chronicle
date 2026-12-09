// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Identifies the replica set a client is connected to, from what the driver's cluster monitoring already knows.
/// </summary>
/// <remarks>
/// Seed lists are aliases: different host names can reach the same deployment. A replica set names itself and its
/// members in every hello reply, so two clients reach the same replica set when they report the same set name
/// and share a member. The members are compared rather than required to be equal, so a reconfiguration seen by one
/// client a moment before the other does not split one deployment in two. Standalone servers, sharded clusters and
/// load-balanced deployments report no such identity, and neither does a client that has not connected yet.
/// </remarks>
internal sealed class MongoDBDeployment
{
    readonly string _setName;
    readonly HashSet<string> _members;

    MongoDBDeployment(string setName, HashSet<string> members)
    {
        _setName = setName;
        _members = members;
    }

    /// <summary>
    /// Identifies the deployment a client is connected to, without contacting the server.
    /// </summary>
    /// <param name="client">The native client.</param>
    /// <returns>The deployment, or null when the client cannot identify it.</returns>
    public static MongoDBDeployment? Of(IMongoClient client)
    {
        var description = client.Cluster?.Description;
        if (description is null)
        {
            return null;
        }

        string? setName = null;
        var members = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var server in description.Servers)
        {
            if (server.ReplicaSetConfig is not { Name: { Length: > 0 } name } config)
            {
                continue;
            }

            // Servers that disagree on the set name are not one replica set.
            if (setName is not null && !string.Equals(setName, name, StringComparison.Ordinal))
            {
                return null;
            }

            setName = name;
            members.UnionWith(config.Members.Select(Describe));
        }

        return setName is null || members.Count == 0 ? null : new(setName, members);
    }

    /// <summary>
    /// Determines whether two clients reach the same deployment.
    /// </summary>
    /// <param name="other">The other deployment.</param>
    /// <returns>True when both are the same replica set.</returns>
    public bool IsSameAs(MongoDBDeployment other) =>
        string.Equals(_setName, other._setName, StringComparison.Ordinal) && _members.Overlaps(other._members);

    static string Describe(EndPoint endPoint) => endPoint switch
    {
        DnsEndPoint dns => $"{dns.Host}:{dns.Port}",
        _ => endPoint.ToString() ?? string.Empty
    };
}
