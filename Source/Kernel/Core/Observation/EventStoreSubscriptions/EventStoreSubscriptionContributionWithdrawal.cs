// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Decides which events withdrawing a contribution appends.
/// </summary>
internal static class EventStoreSubscriptionContributionWithdrawal
{
    /// <summary>
    /// Gets the events to append, preserving any legacy registration when the last contribution is withdrawn.
    /// </summary>
    /// <param name="lifecycle">The folded lifecycle of the subscription.</param>
    /// <param name="contributor">The contributor that withdraws.</param>
    /// <returns>
    /// No events when the contributor has no live contribution. The withdrawal, followed by
    /// <see cref="EventStoreSubscriptionRemoved"/> if no contributions or legacy registration remain.
    /// </returns>
    internal static IReadOnlyList<object> EventsFor(EventStoreSubscriptionLifecycle lifecycle, EventStoreSubscriptionContributor contributor)
    {
        if (lifecycle is not EventStoreSubscriptionLifecycle.Live live || !live.Contributions.ContainsKey(contributor)) return [];
        var withdrawn = new EventStoreSubscriptionContributionWithdrawn(contributor.Owner, contributor.Principal);
        return live.LegacyEventTypes is null && live.Contributions.Count == 1 ? [withdrawn, new EventStoreSubscriptionRemoved()] : [withdrawn];
    }
}
