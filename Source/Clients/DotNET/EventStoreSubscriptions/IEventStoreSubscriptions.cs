// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Defines the API for managing event store subscriptions.
/// </summary>
public interface IEventStoreSubscriptions
{
    /// <summary>
    /// Subscribe to events from a source event store's outbox.
    /// </summary>
    /// <param name="subscriptionId">The unique identifier for this subscription.</param>
    /// <param name="sourceEventStore">The name of the source event store to subscribe to.</param>
    /// <param name="configure">Optional callback to configure the subscription (e.g. filter event types).</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A subscription in compatibility delivery is added even when it does not listen to its event types in time.
    /// Call <see cref="WaitUntilReady"/> before publishing events the subscription must receive.
    /// </remarks>
    Task Subscribe(EventStoreSubscriptionId subscriptionId, string sourceEventStore, Action<IEventStoreSubscriptionBuilder>? configure = default);

    /// <summary>
    /// Remove a subscription by its identifier.
    /// </summary>
    /// <param name="subscriptionId">The <see cref="EventStoreSubscriptionId"/> to remove.</param>
    /// <returns>Awaitable task.</returns>
    Task Unsubscribe(EventStoreSubscriptionId subscriptionId);

    /// <summary>
    /// Wait until a subscription listens to its event types.
    /// </summary>
    /// <param name="subscriptionId">The <see cref="EventStoreSubscriptionId"/> to wait for.</param>
    /// <param name="timeout">The longest time to wait. The kernel caps it at its configured subscription readiness timeout; zero answers <see cref="EventStoreSubscriptionReadiness.NotReady"/> without checking.</param>
    /// <returns>The <see cref="EventStoreSubscriptionReadiness"/>; <see cref="EventStoreSubscriptionReadiness.Unknown"/> when the kernel predates the check, which does not mean the subscription is ready.</returns>
    /// <remarks>
    /// Custom implementations report <see cref="EventStoreSubscriptionReadiness.Unknown"/> until they implement this method.
    /// </remarks>
    Task<EventStoreSubscriptionReadiness> WaitUntilReady(EventStoreSubscriptionId subscriptionId, TimeSpan timeout) =>
        Task.FromResult(EventStoreSubscriptionReadiness.Unknown);

    /// <summary>
    /// Get all subscriptions registered for this event store.
    /// </summary>
    /// <returns>A collection of <see cref="EventStoreSubscriptionDefinition"/>.</returns>
    Task<IEnumerable<EventStoreSubscriptionDefinition>> GetAll();
}
