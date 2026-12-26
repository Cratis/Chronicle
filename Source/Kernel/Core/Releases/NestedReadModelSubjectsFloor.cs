// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>The cluster compatibility floor for storing the compliance subject of a nested read model property under its path.</summary>
public static class NestedReadModelSubjectsFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <returns>True when path keys may be introduced in a read model that has none; otherwise false.</returns>
    /// <remarks>
    /// The silos can run different releases, as long as every one of them can read path keys. A read model that already has path keys
    /// keeps them below the floor, because going back would give a value to somebody it does not belong to.
    /// </remarks>
    public static bool IsReached(IClusterReleases? releases)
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

        return summary.Releases.All(_ => !KernelVersion.IsKnown(_.Release) || _.Release >= ClusterReleaseBoundary.NestedReadModelSubjects);
    }
}
