// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// Gets whether a binding is live. An empty explicitly typed binding is deferred by routing.
    /// </summary>
    bool HasLiveSubscription => _subscription.IsSubscribed && (State.SubscribesToAllEvents || _subscription.EventTypes.Count > 0);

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
        await using var admission = await AdmitRehearsalObserverStart();
        if (await RelinquishOwnershipIfMoved()) return;
        var allowQuarantinedWebhook = typeof(Webhooks.IWebhookObserverSubscriber).IsAssignableFrom(typeof(TObserverSubscriber));
        var guard = new ReconciliationGuard(this, allowQuarantinedWebhook, subscriberArgs is not ConnectedClient);

        // Unlike explicit registration, this serialized operation has no authority to release quarantine,
        // replace recovery owed to an operator clearance, or reload a stored cursor over live progress.
        if (await guard.RefusesAtEntry()) return;
        var types = subscribesToAllEvents ? [] : eventTypes.ToArray();
        await ValidateGenerationDelivery(types, generationDelivery);
        if (guard.RefusesRecovery()) return;
        var schemas = await storage.GetEventStore(_observerKey.EventStore).EventTypes.GetFor(types);
        if (guard.RefusesRecovery()) return;

        // Another instance of a client already observed with this exact definition is only one more fan-out target.
        if (!subscribesToAllEvents && subscriberArgs is ConnectedClient connectedClient &&
            await TryRestoreAsAnotherClientInstance<TObserverSubscriber>(type, types, siloAddress, connectedClient, isReplayable, filters, generationDelivery, schemas))
        {
            return;
        }

        try
        {
            await BeginAlertLifecycle();
            if (guard.RefusesRecovery()) return;
            _eventTypeSchemas = schemas.ToDictionary(schema => schema.Type);
            _subscriptionSetupFailed = true;

            if (subscribesToAllEvents)
            {
                await SetUpAllEventsSubscription<TObserverSubscriber>(type, siloAddress, subscriberArgs, isReplayable, guard.RefusesBindingReplacement);
            }
            else
            {
                await SetUpSubscription<TObserverSubscriber>(type, types, siloAddress, subscriberArgs, isReplayable, filters, generationDelivery, guard.RefusesBindingReplacement);
            }

            await RecoverReconciledSubscription(allowQuarantinedWebhook, guard.RefusesRecovery);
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
    [LoggerMessage(LogLevel.Warning, "Could not verify partition replay ownership during subscription reconciliation")]
    static partial void FailedLookingUpPartitionReplayOwners(ILogger logger, Exception exception);

    async Task<bool> LeaveEntryStrandedByFailedSetup()
    {
        if (!_subscriptionSetupFailed || _recoveriesInProgress != 0 || IsQuarantined || await GetCurrentState() is not CatchingUpInFlight)
        {
            return false;
        }

        await TransitionTo<Disconnected>();
        return true;
    }

    Task RecoverSubscribedPartitionRepairs(int recovery) => IsRecoverySuperseded(recovery)
        ? Task.CompletedTask
        : DrainCatchUpPartitionReplays();

    async Task RecoverReconciledSubscription(bool allowQuarantinedWebhook, Func<bool> cannotReconcile)
    {
        // Keep the current state through awaited setup so failure callbacks can still establish quarantine.
        // Disconnected deliberately refuses ordinary quarantine transitions.
        if (cannotReconcile()) return;
        if (IsQuarantined)
        {
            _subscriptionSetupFailed = false;
            await ReconcileWebhookProbe();
            return;
        }
        if (allowQuarantinedWebhook && !await ValidateStoredWebhookTarget()) return;
        await TransitionTo<Disconnected>();
        if (cannotReconcile()) return;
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
    /// another event sequence would otherwise move the definition back to itself.
    /// </remarks>
    bool CannotReconcileSubscription(bool allowQuarantinedWebhook = false) =>
        _removed || IsRetired || !KeyOwnsDefinition || State.AlertDisposition == AlertDisposition.Retired ||
        (!allowQuarantinedWebhook && (IsQuarantined || State.RunningState == ObserverRunningState.Quarantined)) ||
        _recoverSubscriptionAfterQuarantine || _retryRecoveryAfterQuarantine;

    /// <summary>
    /// Checks for replay ownership that a negative job lookup cannot rule out.
    /// </summary>
    /// <param name="partitionReplayStartVersion">The replay admission version captured before looking up jobs.</param>
    /// <returns>True when a replay is active, in flight, or may have started since the lookup.</returns>
    bool ReplayMayOwnSubscription(int partitionReplayStartVersion) =>
        State.IsReplaying || State.RunningState == ObserverRunningState.Replaying || _partitionReplayStartsInFlight > 0 ||
        (State.ReplayingPartitions.Count > 0 && _partitionReplayStartVersion != partitionReplayStartVersion);

    async Task<bool> HasOutstandingPartitionReplay()
    {
        if (State.ReplayingPartitions.Count == 0) return false;

        try
        {
            var result = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobs();

            // A failed lookup is not proof of an orphan. Use the same ownership criteria as routing.
            return !result.TryGetResult(out var jobs) || jobs
                .PartitionsHeldBy<ReplayObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State)
                .Overlaps(State.ReplayingPartitions);
        }
        catch (Exception exception)
        {
            FailedLookingUpPartitionReplayOwners(logger, exception);
            return true;
        }
    }

    EventType[] MergeSubscribedEventTypes(IEnumerable<EventType> eventTypes) => eventTypes.Concat(_subscription.EventTypes)
        .GroupBy(eventType => eventType.Id)
        .Select(group => group.OrderByDescending(eventType => eventType.Generation.Value).First())
        .ToArray();

    sealed class ReconciliationGuard(Observer observer, bool allowQuarantinedWebhook, bool isKernelBinding)
    {
        readonly bool _replacesLiveBinding = isKernelBinding && observer.HasLiveSubscription;
        readonly int _partitionReplayStartVersion = observer._partitionReplayStartVersion;

        public async Task<bool> RefusesAtEntry() => RefusesRecovery() ||
            (_replacesLiveBinding && await observer.HasOutstandingPartitionReplay()) || RefusesRecovery();

        public bool RefusesBindingReplacement() => Refuses(isKernelBinding && observer.HasLiveSubscription);

        /// <summary>
        /// Checks if recovery would disrupt a replay that already had a live binding at entry.
        /// </summary>
        /// <returns>True when recovery must not run.</returns>
        public bool RefusesRecovery() => Refuses(_replacesLiveBinding);

        bool Refuses(bool replacingLiveBinding) => observer.CannotReconcileSubscription(allowQuarantinedWebhook) ||
            (replacingLiveBinding && observer.ReplayMayOwnSubscription(_partitionReplayStartVersion));
    }
}
