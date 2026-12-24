// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>The check shared by the projection future floors.</summary>
internal static class ClusterReleaseFloor
{
    /// <summary>
    /// Gets whether every silo runs a release at or after a boundary. The silos can run different releases.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <param name="boundary">The first release that reaches the floor.</param>
    /// <returns>True when every silo is known to be at or after the boundary; otherwise false.</returns>
    internal static bool IsReached(IClusterReleases? releases, SemanticVersion boundary)
    {
        if (releases is null)
        {
            return false;
        }

        var summary = releases.Summarize();
        if (summary is null || summary.Unpublished > 0 || summary.Omitted > 0 || summary.Releases.Count == 0)
        {
            return false;
        }

        return summary.Releases.All(_ => !KernelVersion.IsKnown(_.Release) || _.Release >= boundary);
    }
}
