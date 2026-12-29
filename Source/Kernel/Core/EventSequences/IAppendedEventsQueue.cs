// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Defines a queue for appended events.
/// </summary>
[Version(3)]
public interface IAppendedEventsQueue : IGrainWithIntegerCompoundKey
{
    /// <summary>
    /// Enqueue an appended event.
    /// </summary>
    /// <param name="appendedEvents">Collection of <see cref="AppendedEvent"/> to enqueue.</param>
    /// <returns>Awaitable task.</returns>
    Task Enqueue(IEnumerable<AppendedEvent> appendedEvents);

    /// <summary>
    /// Discards live subscriptions and queued events and waits for outstanding delivery to stop before a development or integration storage wipe.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Development reset only; the activation must be deactivated afterwards, not reused for production delivery.</remarks>
    [AlwaysInterleave]
    Task ResetForDevelopment();

    /// <summary>
    /// Subscribe an observer to the queue.
    /// </summary>
    /// <param name="observerKey"><see cref="ObserverKey"/> for the subscriber to subscribe.</param>
    /// <param name="eventTypes">Collection of <see cref="EventType"/> to subscribe to.</param>
    /// <param name="filters">Optional <see cref="ObserverFilters"/> to apply when dispatching events.</param>
    /// <returns>Awaitable task.</returns>
    Task Subscribe(ObserverKey observerKey, EventTypeSet eventTypes, ObserverFilters? filters = null);

    /// <summary>
    /// Subscribe an observer to every event appended to the queue, whatever its type - including event types that do
    /// not exist yet.
    /// </summary>
    /// <param name="observerKey"><see cref="ObserverKey"/> for the subscriber to subscribe.</param>
    /// <param name="filters">Optional <see cref="ObserverFilters"/> to apply when dispatching events.</param>
    /// <returns>Awaitable task.</returns>
    Task SubscribeToAllEventTypes(ObserverKey observerKey, ObserverFilters? filters = null);

    /// <summary>
    /// Unsubscribe an observer from the queue.
    /// </summary>
    /// <param name="observerKey"><see cref="ObserverKey"/> for the subscriber to unsubscribe.</param>
    /// <returns>Awaitable task.</returns>
    Task Unsubscribe(ObserverKey observerKey);

    /// <summary>
    /// Recover the queue's subscribed observers through their catch-up path, dropping their live subscriptions.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The queue does this on its own when back-pressure makes it skip a batch. It is exposed so the same recovery
    /// can be driven from the append side when a batch never reached the queue at all - the events are durable
    /// either way, and catch-up re-reads them from each observer's persisted cursor.
    /// </remarks>
    Task SpillToCatchup();

    /// <summary>
    /// Tells the queue that events stored before the given one may never have been handed over, so every subscription is
    /// compared with storage again until it is known to have missed nothing up to that event.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> every subscription has to be verified through.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// An event is stored before it is handed over. When the silo of the event sequence is lost between the two, the queue
    /// survives with its subscriptions and nothing else would tell it that an event is missing.
    /// </remarks>
    Task VerifyLiveDeliveryThrough(EventSequenceNumber sequenceNumber);

    /// <summary>
    /// Get a snapshot of the current subscriptions on the queue.
    /// </summary>
    /// <returns>Collection of <see cref="AppendedEventsQueueObserverSubscription"/> currently subscribed.</returns>
    /// <remarks>
    /// Used by <see cref="IAppendedEventsQueues"/> to reconcile its routing index on activation, since a queue's
    /// subscriptions can outlive the routing grain's in-memory state.
    /// </remarks>
    Task<IReadOnlyList<AppendedEventsQueueObserverSubscription>> GetSubscriptions();

    /// <summary>
    /// Hands every subscribed observer the given events are meant for to its catch-up path, dropping its live
    /// subscription, without delivering the events live.
    /// </summary>
    /// <param name="appendedEvents">The durable events that were committed without live delivery.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Used by an import commit (decision 0023), after each chunk is durable: the chunk is not delivered live, so an
    /// ordinary append delivered after it would carry an observer's cursor past imported events it has not seen. This is
    /// the spill the queue applies to a lagging observer under back-pressure; an observer that is not subscribed, because
    /// it is already catching up, is left alone and gets no second catch-up. Catch-up reads from the observer's own
    /// cursor, so it delivers the imported events and any ordinary appends that interleave with them, in order.
    /// </remarks>
    Task SpillMatchingToCatchup(IEnumerable<AppendedEvent> appendedEvents);

    /// <summary>
    /// Marks the subscription of an observer that is leaving its activation as dormant, keeping it so an event wakes the observer.
    /// </summary>
    /// <param name="observerKey"><see cref="ObserverKey"/> of the observer that is being released.</param>
    /// <returns>True when the subscription is kept as dormant; false when the observer must stay subscribed the ordinary way.</returns>
    /// <remarks>
    /// Refused when the observer has no subscription here, or when events are still queued for it or being delivered, so a
    /// release never strands events in a lane. A dormant subscription is woken by an event, under the wake admission of the
    /// silo, and by the safety net (decision 0034), and is no longer dormant once the observer subscribes again.
    /// </remarks>
    Task<bool> TryMarkDormant(ObserverKey observerKey);

    /// <summary>
    /// Gets whether the subscription of an observer is kept as dormant: the observer has no activation and an event or the safety net wakes it.
    /// </summary>
    /// <param name="observerKey"><see cref="ObserverKey"/> of the observer.</param>
    /// <returns>True when the observer is dormant.</returns>
    /// <remarks>
    /// Answered from the queue alone, so a listing or an inspection can tell a dormant observer from a resident one without
    /// activating it (decision 0034). It is false once the observer has been woken, even if the activation is not done yet.
    /// </remarks>
    [AlwaysInterleave]
    Task<bool> IsDormant(ObserverKey observerKey);
}
