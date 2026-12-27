// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>The cluster compatibility floor for ending the steps of a whole-observer replay at a fixed event (#7340).</summary>
public static class WholeReplayEndFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <returns>True when the steps may have a fixed end; otherwise false.</returns>
    /// <remarks>
    /// The silos can run different releases, as long as every one of them is at or after <see cref="ClusterReleaseBoundary.WholeReplayEnd"/>.
    /// A release that cannot be identified (a development build) reaches the floor only when it is the only one in the cluster.
    /// </remarks>
    public static bool IsReached(IClusterReleases? releases)
    {
        var summary = releases?.Summarize();
        if (summary is null || summary.Unpublished > 0 || summary.Omitted > 0 || summary.Releases.Count == 0)
        {
            return false;
        }

        return summary.Releases.All(_ => KernelVersion.IsKnown(_.Release) ? _.Release >= ClusterReleaseBoundary.WholeReplayEnd : summary.Releases.Count == 1);
    }
}
