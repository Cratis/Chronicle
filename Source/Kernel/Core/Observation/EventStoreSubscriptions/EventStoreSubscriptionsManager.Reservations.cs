// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <content>
/// Tracks legacy callers that reserve before appending. Reservations are hints for the readiness wait, not published definitions.
/// </content>
public partial class EventStoreSubscriptionsManager
{
    readonly HashSet<EventStoreSubscriptionId> _legacyReservations = [];

    /// <inheritdoc/>
    public async Task Reserve(EventStoreSubscriptionDefinition definition, Guid reservation)
    {
        await FollowReleaseFloor();
        if (!_historyApplies)
        {
            _legacyReservations.Add(definition.Identifier);
        }

        await TryReconcile(definition.Identifier);
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseReservation(EventStoreSubscriptionId subscriptionId, Guid reservation)
    {
        await FollowReleaseFloor();
        if (reservation != Guid.Empty)
        {
            _legacyReservations.Remove(subscriptionId);
        }

        await TryReconcile(subscriptionId);
        return false;
    }
}
