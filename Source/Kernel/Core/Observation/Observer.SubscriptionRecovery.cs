// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    public async Task<bool> NeedsSubscriptionRecovery(EventTypeSet eventTypes)
    {
        if (_removed || IsRetired || State.AlertDisposition == AlertDisposition.Retired || State.RunningState == ObserverRunningState.Quarantined)
        {
            return false;
        }

        if (_subscriptionSetupFailed) return true;

        var currentState = await GetCurrentState();
        if (currentState is Observing or States.Replay)
        {
            // Reconciliation can hold a registry snapshot older than a concurrent registration's subscription.
            // Extra types and newer generations are already covered and must never trigger a narrowing refresh.
            var subscribedGenerations = _subscription.EventTypes
                .GroupBy(eventType => eventType.Id)
                .ToDictionary(group => group.Key, group => group.Max(eventType => eventType.Generation.Value));

            return eventTypes.Any(expected => !subscribedGenerations.TryGetValue(expected.Id, out var generation) ||
                generation < expected.Generation.Value);
        }

        return currentState is Disconnected or Routing or CatchingUpInFlight &&
            (!_subscription.IsSubscribed || _subscriptionSetupFailed);
    }

    /// <inheritdoc/>
    public async Task<EventTypeSet> SubscribeAdditively<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs = null,
        bool isReplayable = true,
        ObserverFilters? filters = null)
        where TObserverSubscriber : IObserverSubscriber
    {
        await SubscribeToEventTypes<TObserverSubscriber>(type, eventTypes, siloAddress, subscriberArgs, isReplayable, filters, additive: true, reactivateRetired: false);

        return _subscription.EventTypes;
    }

    /// <inheritdoc/>
    public async Task<EventTypeSet> RecoverStalledSubscription<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs = null,
        bool isReplayable = true,
        ObserverFilters? filters = null)
        where TObserverSubscriber : IObserverSubscriber
    {
        if (CannotReconcileSubscription() || !await NeedsSubscriptionRecovery(eventTypes)) return _subscription.EventTypes;
        await ReconcileSubscription<TObserverSubscriber>(type, EventTypeSet.From(MergeSubscribedEventTypes(eventTypes)), siloAddress, false, subscriberArgs: subscriberArgs, isReplayable: isReplayable, filters: filters);

        return _subscription.EventTypes;
    }

    /// <inheritdoc/>
    public async Task ReconcileSubscription<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        bool subscribesToAllEvents,
        EventGenerationDelivery generationDelivery = EventGenerationDelivery.Compatibility,
        object? subscriberArgs = default,
        bool isReplayable = true,
        ObserverFilters? filters = default)
        where TObserverSubscriber : IObserverSubscriber
    {
        if (await RelinquishOwnershipIfMoved()) return;
        var replacesLiveBinding = subscriberArgs is not ConnectedClient && _subscription.IsSubscribed;
        bool CannotReconcile() => CannotReconcileSubscription(typeof(Webhooks.IWebhookObserverSubscriber).IsAssignableFrom(typeof(TObserverSubscriber)), replacesLiveBinding);

        // Unlike explicit registration, this serialized operation has no authority to release quarantine,
        // replace recovery owed to an operator clearance, or reload a stored cursor over live progress.
        if (CannotReconcile()) return;
        var types = subscribesToAllEvents ? [] : eventTypes.ToArray();
        await ValidateGenerationDelivery(types, generationDelivery);
        if (CannotReconcile()) return;
        var schemas = await storage.GetEventStore(_observerKey.EventStore).EventTypes.GetFor(types);
        if (CannotReconcile()) return;

        // Another instance of a client already observed with this exact definition is only one more fan-out target.
        if (!subscribesToAllEvents && subscriberArgs is ConnectedClient connectedClient &&
            await TryRestoreAsAnotherClientInstance<TObserverSubscriber>(type, types, siloAddress, connectedClient, isReplayable, filters, generationDelivery, schemas))
        {
            return;
        }

        try
        {
            await BeginAlertLifecycle();
            if (CannotReconcile()) return;
            _eventTypeSchemas = schemas.ToDictionary(schema => schema.Type);
            _subscriptionSetupFailed = true;

            if (subscribesToAllEvents)
            {
                await SetUpAllEventsSubscription<TObserverSubscriber>(type, siloAddress, subscriberArgs, isReplayable, reconcile: true);
            }
            else
            {
                await SetUpSubscription<TObserverSubscriber>(type, types, siloAddress, subscriberArgs, isReplayable, filters, generationDelivery, reconcile: true);
            }

            await RecoverReconciledSubscription(typeof(Webhooks.IWebhookObserverSubscriber).IsAssignableFrom(typeof(TObserverSubscriber)), replacesLiveBinding);
        }
        catch
        {
            _subscriptionSetupFailed = true;
            throw;
        }
    }

    /// <summary>
    /// Leaves an in-flight catch-up entry that an earlier subscription setup on this activation failed to complete.
    /// </summary>
    /// <returns>True when the observer was disconnected so that setup can recover it; otherwise false.</returns>
    /// <remarks>
    /// A failed entry write strands the machine in <see cref="CatchingUpInFlight"/>, which cannot enter itself and
    /// whose onward transition was dropped. Only the recorded setup failure tells that apart from a healthy entry
    /// that is still running, so neither the state nor a persisted running state is taken as evidence on its own.
    /// Progress is kept and no authority to release quarantine is granted.
    /// </remarks>
    async Task<bool> LeaveEntryStrandedByFailedSetup()
    {
        if (!_subscriptionSetupFailed || _recoveriesInProgress != 0 || IsQuarantined || await GetCurrentState() is not CatchingUpInFlight)
        {
            return false;
        }

        await TransitionTo<Disconnected>();
        return true;
    }

    async Task RecoverReconciledSubscription(bool allowQuarantinedWebhook, bool refuseWhileReplaying)
    {
        // Keep the current state through awaited setup so failure callbacks can still establish quarantine.
        // Disconnected deliberately refuses ordinary quarantine transitions.
        if (CannotReconcileSubscription(allowQuarantinedWebhook, refuseWhileReplaying)) return;
        if (IsQuarantined)
        {
            _subscriptionSetupFailed = false;
            await ReconcileWebhookProbe();
            return;
        }
        if (allowQuarantinedWebhook && !await ValidateStoredWebhookTarget()) return;
        await TransitionTo<Disconnected>();
        if (CannotReconcileSubscription(allowQuarantinedWebhook, refuseWhileReplaying)) return;
        await RecoverAfterSubscribing(leavesQuarantine: false);

        // Do not clear a stranded entry merely because recovery returned without throwing.
        // Healthy catch-up and deferred routing need not have finished for setup to be established.
        _subscriptionSetupFailed = await GetCurrentState() is CatchingUpInFlight;
    }

    /// <summary>
    /// Gets whether kernel-initiated reconciliation must leave the subscription alone.
    /// </summary>
    /// <param name="allowQuarantinedWebhook">Whether a quarantined webhook observer may still be reconciled.</param>
    /// <returns>True when reconciliation must not run.</returns>
    /// <remarks>
    /// Reconciling sets the definition's event sequence to this key's, so an activation whose definition lives on
    /// another event sequence would otherwise move the definition back to itself. A replay owns the live subscription of
    /// the observer, whole or per partition, so the kernel replacing it would take the observer out of the replay. A
    /// persisted replay marker with no live subscription is not ownership: nothing is delivering, the reconciliation
    /// attaches the subscription and routing resumes the replay job. A client restoring its own subscription is not
    /// refused, since the replay delivers to that client's target. Catch-up is not refused: it keeps the live subscription
    /// it was started
    /// with, and an observer whose subscription was lost during it needs the reconciliation to resume.
    /// </remarks>
    /// <param name="refuseWhileReplaying">Whether a replay in progress refuses it, which it does where the reconciliation would replace a live subscription.</param>
    bool CannotReconcileSubscription(bool allowQuarantinedWebhook = false, bool refuseWhileReplaying = false) =>
        _removed || IsRetired || !KeyOwnsDefinition || State.AlertDisposition == AlertDisposition.Retired ||
        (!allowQuarantinedWebhook && (IsQuarantined || State.RunningState == ObserverRunningState.Quarantined)) ||
        _recoverSubscriptionAfterQuarantine || _retryRecoveryAfterQuarantine ||
        (refuseWhileReplaying && IsReplayOwningSubscription());

    /// <summary>
    /// Gets whether a replay owns the subscription of the observer, the whole observer or a partition of it.
    /// </summary>
    /// <returns>True when a replay is in progress.</returns>
    bool IsReplayOwningSubscription() =>
        State.IsReplaying || State.RunningState == ObserverRunningState.Replaying || State.ReplayingPartitions.Count > 0;

    EventType[] MergeSubscribedEventTypes(IEnumerable<EventType> eventTypes) => eventTypes.Concat(_subscription.EventTypes)
        .GroupBy(eventType => eventType.Id)
        .Select(group => group.OrderByDescending(eventType => eventType.Generation.Value).First())
        .ToArray();
}
