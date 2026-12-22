// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Defines the contract for working with event store subscriptions.
/// </summary>
[Service]
public interface IEventStoreSubscriptions
{
    /// <summary>
    /// Add event store subscriptions.
    /// </summary>
    /// <param name="request">The <see cref="AddEventStoreSubscriptions"/> holding the subscriptions to add.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    [Operation]
    Task Add(AddEventStoreSubscriptions request, CallContext context = default);

    /// <summary>
    /// Remove event store subscriptions.
    /// </summary>
    /// <param name="request">The <see cref="RemoveEventStoreSubscriptions"/> request.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    [Operation]
    Task Remove(RemoveEventStoreSubscriptions request, CallContext context = default);

    /// <summary>
    /// Gets all event store subscriptions for a target event store.
    /// </summary>
    /// <param name="request"><see cref="GetEventStoreSubscriptionsRequest"/>.</param>
    /// <returns><see cref="IEnumerable{T}"/> of <see cref="EventStoreSubscriptionDefinition"/>.</returns>
    [Operation]
    Task<IEnumerable<EventStoreSubscriptionDefinition>> GetSubscriptions(GetEventStoreSubscriptionsRequest request);

    /// <summary>
    /// Wait until event store subscriptions listen to their event types.
    /// </summary>
    /// <param name="request">The <see cref="WaitForEventStoreSubscriptions"/> request.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>The <see cref="EventStoreSubscriptionsReadiness"/> naming the subscriptions that were not ready in time.</returns>
    /// <remarks>
    /// <see cref="Add"/> does not fail when a subscription in compatibility delivery is not ready in time. A client that publishes
    /// right after adding one can call this to learn whether the subscription is listening yet.
    /// </remarks>
    [Operation]
    Task<EventStoreSubscriptionsReadiness> WaitUntilReady(WaitForEventStoreSubscriptions request, CallContext context = default);

    /// <summary>
    /// Adds subscriptions and reports readiness without hiding a committed registration behind a readiness timeout.
    /// </summary>
    /// <param name="request">The subscriptions to add to the target event store.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>One result per subscription, with a revision only for a registration appended by this call.</returns>
    [Operation]
    Task<AddedEventStoreSubscriptions> AddWithRevisions(AddEventStoreSubscriptions request, CallContext context = default);

    /// <summary>
    /// Takes back an intact registration at the tail only if its lifecycle and touch revision still match and there are
    /// no live contributions. Restores the preceding registration or removes the subscription if none existed.
    /// </summary>
    /// <param name="request">The subscription and registration revision to withdraw.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>The outcome and the latest revision the caller may withdraw, when one exists.</returns>
    [Operation]
    Task<EventStoreSubscriptionWithdrawal> Withdraw(WithdrawEventStoreSubscription request, CallContext context = default);
}
