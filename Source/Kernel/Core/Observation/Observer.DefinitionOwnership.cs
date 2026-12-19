// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>One read of a state at a time: Orleans refuses a read while another read of the same state is in flight.</summary>
    readonly SerializedStateReads _stateReads = new();
    readonly SerializedStateReads _definitionReads = new();
    readonly SerializedStateReads _failureReads = new();

    /// <summary>
    /// Gets whether this activation's key addresses the event sequence the stored definition is on.
    /// </summary>
    /// <remarks>
    /// Definition and state are stored by observer identifier alone, so an activation under another event sequence
    /// loads the record of the real observer. Such an activation is inert: it never counts as an existing observer,
    /// never persists state or the definition, and rejects operator operations. A definition without an event
    /// sequence belongs to no sequence yet, so any key owns it.
    /// </remarks>
    bool KeyOwnsDefinition => Definition.IsOwnedBy(_observerKey.EventSequenceId);

    /// <summary>
    /// Claims the definition for the event sequence of this key.
    /// </summary>
    /// <param name="type">The type of observer being registered.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Only a registration - a subscription - may do this. Registering an observer on another event sequence is how
    /// it legitimately moves, and the subscription persists the definition on the new sequence.
    /// </remarks>
    async Task ClaimDefinitionForKey(ObserverType type)
    {
        var ownershipChanged = !KeyOwnsDefinition;
        var previous = Definition.EventSequenceId;

        // Tail positions are persisted first, while the inbox still owns the states: claiming erases the marker.
        var leavesOwnInbox = type == ObserverType.Reactor
            && _observerKey.EventSequenceId.IsEventLog
            && (previous == OwnInbox || State.Owner == OwnInbox);
        var positioned = leavesOwnInbox && await PositionNamespacesAtLogTail(previous);
        if (positioned) await ReloadObserverState();

        observerDefinition.State = observerDefinition.State with { EventSequenceId = _observerKey.EventSequenceId };
        if (ownershipChanged || positioned)
        {
            // Failed-partition cleanup checks the stored definition, not this activation's claimed copy.
            if (ownershipChanged) await observerDefinition.WriteStateAsync();
            var eventStore = storage.GetEventStore(_observerKey.EventStore);
            foreach (var @namespace in await eventStore.Namespaces.GetAll())
            {
                await eventStore.GetNamespace(@namespace.Name).Observers.ClaimOwnership(_observerId, _observerKey.EventSequenceId);
            }
        }
    }

    /// <summary>
    /// Writes the failed partitions, unless this activation does not own the definition.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Failed partitions are stored by observer identifier alone, like the definition, so an inert activation writing
    /// them would overwrite those of the real observer. The storage provider refuses such a write as well.
    /// </remarks>
    async Task WriteFailedPartitions()
    {
        if (!KeyOwnsDefinition) return;
        try
        {
            await failures.WriteStateAsync();
            PublishFailedPartitionsGauge();
        }
        catch (ObserverKeyDoesNotMatchDefinition)
        {
            await RelinquishOwnershipIfMoved();
            PublishFailedPartitionsGauge();
        }
    }

    /// <summary>
    /// Makes an activation inert after its stored definition moves to another sequence.
    /// </summary>
    /// <returns>Whether the activation relinquished ownership.</returns>
    async Task<bool> RelinquishOwnershipIfMoved()
    {
        await _definitionReads.Read(observerDefinition.ReadStateAsync);
        if (KeyOwnsDefinition) return false;
        if (!_observerExists) return true;

        _observerExists = false;
        ReleaseGauge();
        _subscription = ObserverSubscription.Unsubscribed;
        _pendingHandledCounts.Clear();
        _pendingRetryReminders.Clear();
        _failureStateWritePending = false;
        await TransitionTo<Disconnected>();
        await RemoveFailedPartitionReminders();
        await UnregisterReminderNamed(AlertReminderName);
        await UnregisterReminderNamed(FailedPartitionWakeupReminderName);
        _failedPartitionWakeup = null;
        await UnregisterReminderNamed(WebhookProbeReminderName);
        logger.LostOwnershipToAnotherEventSequence(_observerId, _observerKey.EventSequenceId, Definition.EventSequenceId);
        DeactivateOnIdle();
        return true;
    }

    /// <summary>
    /// Throws when this activation does not own the stored definition.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="ObserverKeyDoesNotMatchDefinition">The key addresses another event sequence than the definition.</exception>
    /// <exception cref="ObserverActivationIsStale">A registration moved the definition to this key's event sequence after activation.</exception>
    async Task ThrowIfKeyDoesNotOwnDefinition()
    {
        if (KeyOwnsDefinition) return;

        var activatedOn = Definition.EventSequenceId;
        await _definitionReads.Read(observerDefinition.ReadStateAsync);
        if (!KeyOwnsDefinition) throw new ObserverKeyDoesNotMatchDefinition(_observerKey, Definition.EventSequenceId);

        // The definition is shared across namespaces, so a registration through another namespace's activation can
        // move it onto this key's sequence. This activation stayed inert and holds state read under that premise;
        // let a fresh activation take over rather than adopt it.
        DeactivateOnIdle();
        throw new ObserverActivationIsStale(_observerKey, activatedOn);
    }
}
