// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>
/// Represents the release floor for replaying a partition to rebuild the read model of a reducer.
/// </summary>
public static class PartitionRebuildFloor
{
    /// <summary>
    /// Gets whether every silo of the cluster rebuilds the read model when it replays a partition of a reducer.
    /// </summary>
    /// <param name="releases">The releases the cluster runs.</param>
    /// <returns>True only for a complete published set of one release at or after the boundary, or one unknown release.</returns>
    public static bool IsReached(IClusterReleases? releases)
    {
        var summary = releases?.Summarize();
        if (summary is null || summary.Unpublished > 0 || summary.Omitted > 0 || summary.Releases.Count != 1)
        {
            return false;
        }

        var release = summary.Releases[0].Release;
        return !KernelVersion.IsKnown(release) || release >= ClusterReleaseBoundary.PartitionRebuild;
    }
}
