// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Exception that represents an event store subscription registered without any event types.
/// </summary>
/// <remarks>
/// The kernel delivers no events for an empty event type list, and re-registering an existing subscription with one keeps the
/// event types it was registered with before. This major release only logs a
/// warning for such a subscription and registers it; the next major release refuses it with this exception.
/// </remarks>
/// <param name="subscriptionId">The <see cref="EventStoreSubscriptionId"/> of the subscription.</param>
/// <param name="sourceEventStore">The source event store of the subscription.</param>
public class EventStoreSubscriptionHasNoEventTypes(EventStoreSubscriptionId subscriptionId, string sourceEventStore)
    : Exception($"Event store subscription '{subscriptionId}' from '{sourceEventStore}' has no event types. Declare at least one event type, or register event types with the client, before subscribing.");
