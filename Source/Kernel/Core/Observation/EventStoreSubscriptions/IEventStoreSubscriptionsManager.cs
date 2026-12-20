// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Defines a system that is responsible for supervising event store subscriptions.
/// </summary>
[Version(2)]
public interface IEventStoreSubscriptionsManager : IGrainWithStringKey
{
    /// <summary>
    /// Ensure the existence of the subscriptions manager.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Interleaved because it does nothing - its whole purpose is to force activation, so there is no
    /// state for non-reentrancy to protect and nothing to gain from queueing it behind real work.
    /// </remarks>
    [AlwaysInterleave]
    Task Ensure();

    /// <summary>
    /// Get all <see cref="EventStoreSubscriptionDefinition">subscription definitions</see> available.
    /// </summary>
    /// <returns>A collection of <see cref="EventStoreSubscriptionDefinition"/>.</returns>
    Task<IEnumerable<EventStoreSubscriptionDefinition>> GetSubscriptionDefinitions();

    /// <summary>
    /// Add an <see cref="EventStoreSubscriptionDefinition"/> for the event store it belongs to.
    /// </summary>
    /// <param name="definition">The <see cref="EventStoreSubscriptionDefinition"/> to add.</param>
    /// <returns>Awaitable task.</returns>
    Task Add(EventStoreSubscriptionDefinition definition);

    /// <summary>
    /// Remove an event store subscription by its identifier.
    /// </summary>
    /// <param name="subscriptionId">The <see cref="EventStoreSubscriptionId"/> to remove.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(EventStoreSubscriptionId subscriptionId);

    /// <summary>
    /// Wait until a subscription is ready to receive events.
    /// </summary>
    /// <param name="subscriptionId">The <see cref="EventStoreSubscriptionId"/> to wait for.</param>
    /// <param name="timeout">The maximum time to wait.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="TimeoutException">Thrown if the subscription does not become ready within the timeout.</exception>
    Task WaitUntilSubscribed(EventStoreSubscriptionId subscriptionId, TimeSpan timeout);

    /// <summary>
    /// Notifies the manager that a source event store has been added.
    /// Any subscriptions waiting for this source event store should be retried immediately.
    /// </summary>
    /// <param name="sourceEventStore">The source <see cref="EventStoreName"/> that became available.</param>
    /// <returns>Awaitable task.</returns>
    Task SourceEventStoreAdded(EventStoreName sourceEventStore);

    /// <summary>
    /// Reconcile from committed history. Kept for callers that previously reserved before appending.
    /// </summary>
    /// <param name="definition">The definition identifying which subscription to reconcile.</param>
    /// <param name="reservation">The unused legacy reservation token.</param>
    /// <returns>Awaitable task.</returns>
    Task Reserve(EventStoreSubscriptionDefinition definition, Guid reservation);

    /// <summary>
    /// Reconcile from committed history. Kept for callers releasing a legacy reservation.
    /// </summary>
    /// <param name="subscriptionId">The subscription to reconcile.</param>
    /// <param name="reservation">The unused legacy reservation token.</param>
    /// <returns>False, because there is no provisional reservation to release.</returns>
    Task<bool> ReleaseReservation(EventStoreSubscriptionId subscriptionId, Guid reservation);

    /// <summary>Reads the activation-local revision component for a subscription.</summary>
    /// <param name="subscriptionId">The subscription to read.</param>
    /// <returns>The activation identifier and touch counter.</returns>
    Task<(Guid ActivationId, ulong Counter)> GetTouch(EventStoreSubscriptionId subscriptionId);

    /// <summary>Records a covered registration if the tail still matches the registration decision.</summary>
    /// <param name="subscriptionId">The subscription to touch.</param>
    /// <param name="expectedTail">The committed tail observed by the registering call.</param>
    /// <returns>Whether the covered registration was recorded.</returns>
    Task<bool> TryTouch(EventStoreSubscriptionId subscriptionId, EventSequenceNumber expectedTail);

    /// <summary>Appends a withdrawal if both the activation-local revision and the log tail still match.</summary>
    /// <param name="subscriptionId">The subscription to withdraw.</param>
    /// <param name="revision">The committed tail, activation identifier and touch counter to compare.</param>
    /// <param name="events">The removal and optional restoration to append atomically.</param>
    /// <param name="causedBy">The identity that caused the withdrawal.</param>
    /// <returns>Whether the withdrawal was committed.</returns>
    Task<bool> TryAppendWithdrawal(EventStoreSubscriptionId subscriptionId, (EventSequenceNumber Tail, Guid ActivationId, ulong Counter) revision, EventToAppend[] events, Identity causedBy);
}
