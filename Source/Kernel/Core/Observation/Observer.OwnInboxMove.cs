// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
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
    /// Gets the state positioned after the given tail of the event log.
    /// </summary>
    /// <param name="state">The inherited state.</param>
    /// <param name="tail">The tail of the event log, not an actual value when the log is empty.</param>
    /// <returns>The state with the inbox position replaced.</returns>
    /// <remarks>
    /// The inherited position is in inbox numbering. It also seeds in-flight catch-up, so the last handled event is set too.
    /// </remarks>
    static ObserverState AtLogTail(ObserverState state, EventSequenceNumber tail) => tail.IsActualValue
        ? state with { NextEventSequenceNumber = tail.Next(), TailEventSequenceNumber = tail, LastHandledEventSequenceNumber = tail }
        : state with { NextEventSequenceNumber = EventSequenceNumber.First, TailEventSequenceNumber = EventSequenceNumber.Unavailable, LastHandledEventSequenceNumber = EventSequenceNumber.Unavailable };

    /// <summary>
    /// Persists the event-log tail for every namespace whose state is still owned by the inbox of the own event store.
    /// </summary>
    /// <param name="previous">The event sequence the observer moves from.</param>
    /// <returns>True if any namespace was positioned.</returns>
    /// <exception cref="InvalidOperationException">The state of a namespace kept changing while positioning it.</exception>
    /// <remarks>
    /// This runs before the definition moves and before ownership is claimed. The state keeps the inbox as owner until
    /// the claim, so a crash anywhere leaves the namespace recognisable and the next registration positions it again.
    /// </remarks>
    async Task<bool> PositionNamespacesAtLogTail(EventSequenceId previous)
    {
        var positioned = false;
        var eventStore = storage.GetEventStore(_observerKey.EventStore);
        foreach (var @namespace in await eventStore.Namespaces.GetAll())
        {
            var observers = eventStore.GetNamespace(@namespace.Name).Observers;
            for (var attempt = 1; ; attempt++)
            {
                var versioned = await observers.GetVersioned(_observerId);
                if (versioned.Revision == ObserverStateRevision.Absent) break;
                if (!(versioned.State.Owner == OwnInbox || (versioned.State.Owner is null && previous == OwnInbox))) break;

                var tail = await GrainFactory
                    .GetGrain<IEventSequence>(new EventSequenceKey(EventSequenceId.Log, _observerKey.EventStore, @namespace.Name))
                    .GetTailSequenceNumber();

                var result = await observers.Save(AtLogTail(versioned.State, tail), OwnInbox, versioned.Revision);
                if (result.Outcome == ObserverStateSaveOutcome.Saved)
                {
                    positioned = true;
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

        return positioned;
    }
}
