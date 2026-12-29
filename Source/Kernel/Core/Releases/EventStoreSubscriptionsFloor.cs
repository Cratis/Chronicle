// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>
/// The cluster compatibility floor for reconciling event store subscriptions from committed history (#6982).
/// </summary>
/// <remarks>
/// Every published silo must be at or above the boundary; they need not run the same release. A development version
/// that <see cref="KernelVersion.IsKnown"/> does not recognize counts as reaching the floor. An unparsable manifest version
/// counts as unpublished and holds back the floor. A host without a release service or summary (such as an unconfigured
/// test host) keeps its history-based behavior. The kernel's release service always returns a summary, even if it is empty.
/// Reaching <see cref="SubscriptionContributionsFloor"/> implies reaching this floor, but does not follow from it.
/// </remarks>
public static class EventStoreSubscriptionsFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The release information service, if available in this host.</param>
    /// <returns>True when committed history can govern subscriptions; otherwise false.</returns>
    public static bool IsReached(IClusterReleases? releases)
    {
        var summary = releases?.Summarize();
        return summary is null || (summary is { Unpublished: 0, Omitted: 0, Releases.Count: > 0 } &&
            summary.Releases.All(entry => !KernelVersion.IsKnown(entry.Release) || entry.Release >= ClusterReleaseBoundary.CommittedSubscriptions));
    }
}
