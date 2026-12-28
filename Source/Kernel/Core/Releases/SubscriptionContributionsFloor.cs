// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>
/// The cluster compatibility floor for recording event store subscription contributions (#6973).
/// </summary>
/// <remarks>
/// Reached only while every silo is published, every silo runs the same release and that release is at or after
/// <see cref="ClusterReleaseBoundary.SubscriptionContributions"/>. A release that cannot be identified (a development build) reaches the
/// floor. In a mixed cluster the floor is not reached and a contribution is refused, because an earlier silo does not fold the events.
/// </remarks>
public static class SubscriptionContributionsFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <returns>True when contributions may be recorded; otherwise false.</returns>
    public static bool IsReached(IClusterReleases? releases)
    {
        if (releases is null)
        {
            return false;
        }

        var summary = releases.Summarize();
        if (summary is null || summary.Unpublished > 0 || summary.Omitted > 0 || summary.Releases.Count != 1)
        {
            return false;
        }

        var release = summary.Releases[0].Release;
        return !KernelVersion.IsKnown(release) || release >= ClusterReleaseBoundary.SubscriptionContributions;
    }
}
