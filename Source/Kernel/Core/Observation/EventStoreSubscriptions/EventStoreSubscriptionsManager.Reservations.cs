// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <content>
/// Serves legacy callers that reserve before appending. A reservation publishes nothing and is not remembered; the readiness wait reads committed history instead.
/// </content>
public partial class EventStoreSubscriptionsManager
{
    /// <inheritdoc/>
    public async Task Reserve(EventStoreSubscriptionDefinition definition, Guid reservation)
    {
        await FollowReleaseFloor();
        await TryReconcile(definition.Identifier);
    }

    /// <inheritdoc/>
    public async Task<bool> ReleaseReservation(EventStoreSubscriptionId subscriptionId, Guid reservation)
    {
        await FollowReleaseFloor();
        await TryReconcile(subscriptionId);
        return false;
    }
}
