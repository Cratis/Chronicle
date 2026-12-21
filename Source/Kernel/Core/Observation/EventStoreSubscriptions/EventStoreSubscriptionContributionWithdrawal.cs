// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Decides which events withdrawing a contribution appends.
/// </summary>
internal static class EventStoreSubscriptionContributionWithdrawal
{
    /// <summary>
    /// Gets the events to append, in order, so the subscription never stays live with nothing to deliver.
    /// </summary>
    /// <param name="lifecycle">The folded lifecycle of the subscription.</param>
    /// <param name="contributor">The contributor that withdraws.</param>
    /// <returns>
    /// No events when the contributor has no live contribution. The withdrawal when types remain. The withdrawal followed by
    /// <see cref="EventStoreSubscriptionRemoved"/> when the effective set would be empty, because an empty set reads every event type.
    /// </returns>
    internal static IReadOnlyList<object> EventsFor(EventStoreSubscriptionLifecycle lifecycle, EventStoreSubscriptionContributor contributor)
    {
        if (lifecycle is not EventStoreSubscriptionLifecycle.Live live || !live.Contributions.ContainsKey(contributor)) return [];
        var withdrawn = new EventStoreSubscriptionContributionWithdrawn(contributor.Owner, contributor.Principal);
        return live.LegacyEventTypes is null && live.Contributions.Count == 1 ? [withdrawn, new EventStoreSubscriptionRemoved()] : [withdrawn];
    }
}
