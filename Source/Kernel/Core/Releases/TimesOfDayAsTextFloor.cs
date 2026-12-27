// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>
/// The cluster compatibility floor for read models that store their times of day as text (#7102).
/// </summary>
/// <remarks>
/// The silos can run different releases, as long as every one of them knows the choice. A silo whose release is not published yet holds
/// back the floor, because it can be an earlier one. A host without a release service or summary has no other silos to wait for.
/// </remarks>
public static class TimesOfDayAsTextFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, if available in this host.</param>
    /// <returns>True when read models may store their times of day as text; otherwise false.</returns>
    public static bool IsReached(IClusterReleases? releases)
    {
        var summary = releases?.Summarize();
        return summary is null || (summary is { Unpublished: 0, Omitted: 0, Releases.Count: > 0 } &&
            summary.Releases.All(entry => !KernelVersion.IsKnown(entry.Release) || entry.Release >= ClusterReleaseBoundary.TimesOfDayAsText));
    }
}
