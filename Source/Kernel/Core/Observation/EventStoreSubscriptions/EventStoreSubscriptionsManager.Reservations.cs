// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <content>
/// Compatibility triggers for callers that still reserve before appending.
/// </content>
public partial class EventStoreSubscriptionsManager
{
    /// <inheritdoc/>
    public Task Reserve(EventStoreSubscriptionDefinition definition, Guid reservation) => TryReconcile(definition.Identifier);

    /// <inheritdoc/>
    public async Task<bool> ReleaseReservation(EventStoreSubscriptionId subscriptionId, Guid reservation)
    {
        await TryReconcile(subscriptionId);
        return false;
    }
}
