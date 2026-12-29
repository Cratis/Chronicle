// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

#pragma warning disable IDE0060 // Remove unused parameter

/// <summary>
/// Represents a reactor that handles event store subscription lifecycle events.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="storage"><see cref="IStorage"/> for getting all event stores.</param>
/// <param name="logger">The <see cref="ILogger{EventStoreSubscriptionsReactor}"/> for logging.</param>
/// <param name="options">The kernel configuration.</param>
/// <param name="proof">Optional <see cref="IKernelEventProof"/> that verifies who created a subscription.</param>
[Reactor(eventSequence: WellKnownEventSequences.System, systemEventStoreOnly: false, defaultNamespaceOnly: false)]
public class EventStoreSubscriptionsReactor(IGrainFactory grainFactory, IStorage storage, ILogger<EventStoreSubscriptionsReactor> logger, IOptions<ChronicleOptions> options, IKernelEventProof? proof = null) : Reactor
{
    /// <summary>
    /// Handles the addition of an event store subscription.
    /// </summary>
    /// <param name="event">The event containing the subscription information.</param>
    /// <param name="eventContext">The context of the event.</param>
    /// <returns>Await Task.</returns>
    public async Task Added(EventStoreSubscriptionAdded @event, EventContext eventContext)
    {
        logger.AddingSubscription(eventContext.EventSourceId);

        var subscriptionId = new EventStoreSubscriptionId(eventContext.EventSourceId.Value);
        var definition = new EventStoreSubscriptionDefinition(
            subscriptionId,
            @event.SourceEventStore,
            @event.EventTypes)
        {
            GenerationDelivery = @event.GenerationDelivery,
            NamedTags = (@event.NamedTags ?? []).Select(_ => new NamedTag(new TagName(_.Name), _.Value)).ToArray(),

            // The reactor is the authority on the creator: only a verified proof for this exact slot yields one.
            Creator = await ProvenCreator(@event, eventContext)
        };

        var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(eventContext.EventStore.Value);
        await subscriptionsManager.Add(definition);

        logger.SubscriptionAdded(eventContext.EventSourceId, subscriptionId);
    }

    /// <summary>
    /// Handles the removal of an event store subscription.
    /// </summary>
    /// <param name="event">The event containing the subscription information.</param>
    /// <param name="eventContext">The context of the event.</param>
    /// <returns>Await Task.</returns>
    public async Task Removed(EventStoreSubscriptionRemoved @event, EventContext eventContext)
    {
        logger.RemovingSubscription(eventContext.EventSourceId);

        var subscriptionId = new EventStoreSubscriptionId(eventContext.EventSourceId.Value);
        var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(eventContext.EventStore.Value);
        await subscriptionsManager.Remove(subscriptionId);

        logger.SubscriptionRemoved(eventContext.EventSourceId);
    }

    /// <summary>
    /// Reconciles the subscription after a contribution was committed.
    /// </summary>
    /// <param name="event">The committed contribution.</param>
    /// <param name="eventContext">The context of the event.</param>
    /// <returns>Await Task.</returns>
    public Task Contributed(EventStoreSubscriptionContributed @event, EventContext eventContext) => ReconcileSubscription(eventContext);

    /// <summary>
    /// Reconciles the subscription after a contribution withdrawal was committed.
    /// </summary>
    /// <param name="event">The committed withdrawal.</param>
    /// <param name="eventContext">The context of the event.</param>
    /// <returns>Await Task.</returns>
    public Task ContributionWithdrawn(EventStoreSubscriptionContributionWithdrawn @event, EventContext eventContext) => ReconcileSubscription(eventContext);

    /// <summary>
    /// Handles the addition of a source event store and retries any pending subscriptions immediately.
    /// </summary>
    /// <param name="event">The event containing the event store information.</param>
    /// <param name="eventContext">The context of the event.</param>
    /// <returns>Await Task.</returns>
    public async Task EventStoreAdded(EventStoreAdded @event, EventContext eventContext)
    {
        if (eventContext.EventStore != Concepts.EventStoreName.System)
        {
            return;
        }

        var targetEventStores = (await storage.GetEventStores()).ToArray();
        logger.SourceEventStoreAdded(@event.EventStore, targetEventStores.Length);

        var tasks = targetEventStores.Select(targetEventStore =>
            NotifySubscriptionsManagerOfSourceEventStore(targetEventStore, @event.EventStore));
        await Task.WhenAll(tasks);
    }

    Task<bool> ReconcileSubscription(EventContext eventContext)
    {
        var subscriptionId = new EventStoreSubscriptionId(eventContext.EventSourceId.Value);
        var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(eventContext.EventStore.Value);

        // An unmatched token is a no-op on older silos. Here it triggers reconciliation without deleting a live row
        // below the release floor, where only a removal event can delete it.
        return subscriptionsManager.ReleaseReservation(subscriptionId, Guid.Empty);
    }

    async Task<EventStoreSubscriptionCreator?> ProvenCreator(EventStoreSubscriptionAdded @event, EventContext eventContext)
    {
        if (!options.Value.Authentication.EnforceStoreEntitlements || proof is null || string.IsNullOrEmpty(@event.Proof)) return null;
        var sequence = storage.GetEventStore(eventContext.EventStore).GetNamespace(eventContext.Namespace).GetEventSequence(EventSequenceId.System);
        var predecessor = await EventStoreSubscriptionProvenance.PredecessorOf(sequence, eventContext.EventSourceId, eventContext.SequenceNumber);
        return EventStoreSubscriptionProvenance.VerifiedCreator(proof, eventContext, predecessor, @event);
    }

    async Task NotifySubscriptionsManagerOfSourceEventStore(Concepts.EventStoreName targetEventStore, Concepts.EventStoreName sourceEventStore)
    {
        try
        {
            var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(targetEventStore.Value);
            await subscriptionsManager.SourceEventStoreAdded(sourceEventStore);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.ErrorRetryingPendingSubscriptions(ex, targetEventStore, sourceEventStore);
        }
    }
}
