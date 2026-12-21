// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Exception that gets thrown when an event store subscription would be registered without any event types.
/// </summary>
/// <remarks>
/// The kernel reads an empty event type list as every event type in the source event store, so the subscription is refused instead.
/// </remarks>
/// <param name="subscriptionId">The <see cref="EventStoreSubscriptionId"/> of the subscription.</param>
/// <param name="sourceEventStore">The source event store of the subscription.</param>
public class EventStoreSubscriptionHasNoEventTypes(EventStoreSubscriptionId subscriptionId, string sourceEventStore)
    : Exception($"Event store subscription '{subscriptionId}' from '{sourceEventStore}' has no event types. Declare at least one event type, or register event types with the client, before subscribing.");
