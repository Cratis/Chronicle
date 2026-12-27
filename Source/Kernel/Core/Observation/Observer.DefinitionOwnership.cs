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
    bool _relinquished;

    /// <summary>
    /// Gets whether this activation has lost the definition to another event sequence and not got it back.
    /// </summary>
    /// <remarks>
    /// Lifts by itself when a later subscription claims the definition back.
    /// </remarks>
    internal bool HasRelinquishedDefinition => _relinquished && !KeyOwnsDefinition;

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
    /// <returns>Whether the failed partitions were written.</returns>
    /// <remarks>
    /// Failed partitions are stored by observer identifier alone, like the definition, so an inert activation writing
    /// them would overwrite those of the real observer. The storage provider refuses such a write as well.
    /// </remarks>
    async Task<bool> WriteFailedPartitions()
    {
        if (!KeyOwnsDefinition) return false;
        try
        {
            await failures.WriteStateAsync();
            PublishFailedPartitionsGauge();
            return true;
        }
        catch (ObserverKeyDoesNotMatchDefinition)
        {
            await RelinquishOwnershipIfMoved();
            PublishFailedPartitionsGauge();
            return false;
        }
    }

    /// <summary>
    /// Makes an activation inert after its stored definition moves to another sequence, and leaves in a later turn.
    /// </summary>
    /// <returns>Whether the activation relinquished ownership.</returns>
    /// <remarks>
    /// A transition takes the alert mutation lock, so nothing that may run under that lock, or under the state write
    /// lock, may await one. This is therefore safe to call while holding either. If the definition moves away and back
    /// before the deferred turn has run, the still inert activation can refuse a failure that a fresh activation would
    /// have stored.
    /// </remarks>
    async Task<bool> RelinquishOwnershipIfMoved()
    {
        var (moved, becameInert) = await BecomeInertIfMoved();
        if (becameInert) this.ScheduleInSeparateTurn(LeaveRelinquishedDefinition);
        return moved;
    }

    /// <summary>
    /// Makes an activation inert after its stored definition moves to another sequence, and leaves right away.
    /// </summary>
    /// <returns>Whether the activation relinquished ownership.</returns>
    /// <remarks>
    /// Only for callers that hold neither the alert mutation lock nor the state write lock.
    /// </remarks>
    async Task<bool> RelinquishOwnershipNowIfMoved()
    {
        var (moved, becameInert) = await BecomeInertIfMoved();
        if (becameInert) await LeaveRelinquishedDefinition();
        return moved;
    }

    async Task<(bool Moved, bool BecameInert)> BecomeInertIfMoved()
    {
        await _definitionReads.Read(observerDefinition.ReadStateAsync);
        if (KeyOwnsDefinition) return (false, false);
        if (!_observerExists) return (true, false);

        _relinquished = true;
        _observerExists = false;
        ReleaseGauge();
        _subscription = ObserverSubscription.Unsubscribed;
        _pendingHandledCounts.Clear();
        _pendingRetryReminders.Clear();
        _failureStateWritePending = false;
        logger.LostOwnershipToAnotherEventSequence(_observerId, _observerKey.EventSequenceId, Definition.EventSequenceId);
        return (true, true);
    }

    async Task LeaveRelinquishedDefinition()
    {
        // A subscription may have claimed the definition back since the activation became inert.
        if (HasReminderOwner()) return;

        // A call that was in flight when the activation became inert may have queued more work.
        _pendingHandledCounts.Clear();
        _pendingRetryReminders.Clear();
        _failureStateWritePending = false;

        // A step that fails must not keep the others from running.
        List<Exception> errors = [];
        await Attempt(DisconnectAfterStateLeave);
        foreach (var partition in Failures.Partitions.ToArray())
        {
            await Attempt(() => RemoveReminder(partition));
        }

        await Attempt(() => UnregisterReminderNamed(AlertReminderName));
        await Attempt(() => UnregisterReminderNamed(FailedPartitionWakeupReminderName));
        await Attempt(() => UnregisterReminderNamed(WebhookProbeReminderName));
        DeactivateOnIdle();
        if (errors.Count > 0) throw new AggregateException(errors);

        async Task Attempt(Func<Task> step)
        {
            try
            {
                await step();
            }
            catch (Exception error)
            {
                errors.Add(error);
            }
        }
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
