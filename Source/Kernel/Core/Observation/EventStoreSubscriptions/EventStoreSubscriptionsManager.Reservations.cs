// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <content>
/// Provisional registrations. The state lives in memory only, so no grain state changes.
/// </content>
public partial class EventStoreSubscriptionsManager
{
    readonly Dictionary<EventStoreSubscriptionId, (Guid Token, EventStoreSubscriptionDefinition? Fallback)> _reservations = [];

    /// <inheritdoc/>
    public Task Reserve(EventStoreSubscriptionDefinition definition, Guid reservation)
    {
        // A reservation is never proven, so it never carries a creator.
        var reserved = definition with { Creator = null };
        var fallback = _reservations.TryGetValue(reserved.Identifier, out var pending)
            ? pending.Fallback
            : State.Subscriptions.FirstOrDefault(s => s.Identifier == reserved.Identifier);
        _reservations[reserved.Identifier] = (reservation, fallback);
        return Apply(WidenAgainstCommitted(reserved));
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseReservation(EventStoreSubscriptionId subscriptionId, Guid reservation)
    {
        if (!_reservations.TryGetValue(subscriptionId, out var pending) || pending.Token != reservation)
        {
            return false;
        }

        _reservations.Remove(subscriptionId);
        if (pending.Fallback is null)
        {
            await RemoveDefinition(subscriptionId);
        }
        else
        {
            await Apply(pending.Fallback);
        }

        return true;
    }
}
