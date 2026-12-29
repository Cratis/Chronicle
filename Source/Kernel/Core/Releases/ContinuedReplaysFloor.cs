// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Releases;

/// <summary>The cluster compatibility floor for continuing the partitions a reactor's whole-observer replay left unread (#7353).</summary>
public static class ContinuedReplaysFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <returns>True when the partitions may be handed over to the observer; otherwise false, and the whole replay has to run again.</returns>
    /// <remarks>
    /// As for <see cref="WholeReplayEndFloor"/>, a release that cannot be identified (a development build) reaches the floor only
    /// when it is the only one in the cluster.
    /// </remarks>
    public static bool IsReached(IClusterReleases? releases) =>
        WholeReplayEndFloor.IsReached(releases) && ClusterReleaseFloor.IsReached(releases, ClusterReleaseBoundary.ContinuedReplays);
}
