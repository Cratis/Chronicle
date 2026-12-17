// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const int MaxTailPositioningAttempts = 3;

    /// <summary>
    /// Gets the inbox event sequence of the event store this observer belongs to.
    /// </summary>
    EventSequenceId OwnInbox => $"{EventSequenceId.InboxPrefix}{_observerKey.EventStore}";

    /// <summary>
    /// Gets whether a reactor of this key leaves the inbox of its own event store for the event log when moving from the given sequence.
    /// </summary>
    /// <param name="type">The type of observer being registered.</param>
    /// <param name="previous">The event sequence the observer moves from.</param>
    /// <returns>True if it is a reactor leaving its own inbox for the event log.</returns>
    /// <remarks>
    /// The inbox of a reactor's own store never received the events of the log, so history is not replayed from it.
    /// Reducers and projections rebuild from the log, and other inboxes hold real events.
    /// </remarks>
    bool LeavesOwnInbox(ObserverType type, EventSequenceId previous) =>
        type == ObserverType.Reactor && _observerKey.EventSequenceId.IsEventLog && previous == OwnInbox;

    /// <summary>
    /// Positions the reactor in every other namespace at the event-log tail, before the definition moves.
    /// </summary>
    /// <param name="previous">The event sequence the observer moves from.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidOperationException">The state of a namespace kept changing while positioning it.</exception>
    async Task PositionOtherNamespacesAtLogTail(EventSequenceId previous)
    {
        var eventStore = storage.GetEventStore(_observerKey.EventStore);
        foreach (var @namespace in await eventStore.Namespaces.GetAll())
        {
            if (@namespace.Name == _observerKey.Namespace) continue;

            var observers = eventStore.GetNamespace(@namespace.Name).Observers;
            for (var attempt = 1; ; attempt++)
            {
                var versioned = await observers.GetVersioned(_observerId);
                if (versioned.Revision == ObserverStateRevision.Absent) break;
                if (versioned.State.Owner is not null && versioned.State.Owner != previous) break;

                var tail = await GrainFactory
                    .GetGrain<IEventSequence>(new EventSequenceKey(EventSequenceId.Log, _observerKey.EventStore, @namespace.Name))
                    .GetTailSequenceNumber();
                if (!tail.IsActualValue) break;

                var result = await observers.Save(
                    versioned.State with { NextEventSequenceNumber = tail.Next(), TailEventSequenceNumber = tail },
                    previous,
                    versioned.Revision);
                if (result.Outcome == ObserverStateSaveOutcome.Saved)
                {
                    logger.PositionedReactorAtLogTail(_observerId, @namespace.Name, tail);
                    break;
                }

                // A concurrent mover already claimed it.
                if (result.Outcome == ObserverStateSaveOutcome.OwnedByAnotherSequence) break;
                if (attempt >= MaxTailPositioningAttempts)
                {
                    throw new InvalidOperationException($"Could not position observer '{_observerId}' at the event-log tail in namespace '{@namespace.Name}': the state kept changing.");
                }
            }
        }
    }

    /// <summary>
    /// Positions this namespace at the event-log tail when its state is still owned by the inbox of its own event store.
    /// </summary>
    /// <param name="type">The type of observer being registered.</param>
    /// <param name="previous">The event sequence the definition moved from.</param>
    /// <param name="storageWasReset">Whether no state existed in storage.</param>
    /// <returns>Awaitable task.</returns>
    async Task PositionAtLogTailWhenLeavingOwnInbox(ObserverType type, EventSequenceId previous, bool storageWasReset)
    {
        if (storageWasReset || type != ObserverType.Reactor || !_observerKey.EventSequenceId.IsEventLog) return;
        if (State.Owner != OwnInbox && !(State.Owner is null && previous == OwnInbox)) return;

        await PositionAtTail();

        // Stops a later subscription on this activation from positioning again.
        State = State with { Owner = _observerKey.EventSequenceId };
        await EnsureAlertState();
        await WriteStateAsync();
        logger.PositionedReactorAtLogTail(_observerId, _observerKey.Namespace, State.TailEventSequenceNumber);
    }
}
