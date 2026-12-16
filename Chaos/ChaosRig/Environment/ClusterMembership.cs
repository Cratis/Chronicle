// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// An active silo observed in the shared membership store.
/// </summary>
/// <param name="ClusterId">The silo's persisted cluster identity.</param>
/// <param name="Endpoint">The silo's advertised cluster endpoint.</param>
internal sealed record ClusterMembership(string ClusterId, IPEndPoint Endpoint)
{
    /// <summary>Requires exactly the intended pair of active silos in the expected cluster.</summary>
    /// <param name="expectedCluster">The cluster identity configured for this run.</param>
    /// <param name="first">The first kernel's advertised endpoint.</param>
    /// <param name="second">The second kernel's advertised endpoint.</param>
    /// <param name="active">All active members observed in the backend.</param>
    /// <returns>Whether the observations prove that the expected kernels are active in one cluster.</returns>
    internal static bool IsOneCluster(string expectedCluster, IPEndPoint first, IPEndPoint second, IReadOnlyList<ClusterMembership> active) =>
        !first.Equals(second) &&
        active.Count == 2 &&
        active.All(member => member.ClusterId == expectedCluster) &&
        active.Any(member => member.Endpoint.Equals(first)) &&
        active.Any(member => member.Endpoint.Equals(second));
}
