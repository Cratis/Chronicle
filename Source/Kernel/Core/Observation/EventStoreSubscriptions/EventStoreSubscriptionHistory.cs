// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Reads the bounded, committed lifecycle history of a subscription.
/// </summary>
/// <param name="eventStore">The target event store storage.</param>
/// <param name="serializer">The subscription event serializer.</param>
/// <param name="proof">The proof service when creator verification is enabled.</param>
internal sealed class EventStoreSubscriptionHistory(IEventStoreStorage eventStore, IEventSerializer? serializer, IKernelEventProof? proof)
{
    static readonly EventType[] _lifecycleTypes =
    [
        typeof(EventStoreSubscriptionAdded).GetEventType(),
        typeof(EventStoreSubscriptionRemoved).GetEventType(),
        typeof(EventStoreSubscriptionContributed).GetEventType(),
        typeof(EventStoreSubscriptionContributionWithdrawn).GetEventType()
    ];

    readonly Storage.EventSequences.IEventSequenceStorage _sequence = eventStore.GetNamespace(EventStoreNamespaceName.Default).GetEventSequence(EventSequenceId.System);

    /// <summary>
    /// Finds the current committed tail for a subscription.
    /// </summary>
    /// <param name="id">The subscription identifier.</param>
    /// <returns>The scoped tail.</returns>
    internal Task<EventSequenceNumber> TailOf(EventStoreSubscriptionId id) => EventStoreSubscriptionProvenance.TailOf(_sequence, id.Value);

    /// <summary>Reads the mutation epoch; a redaction can change the history without moving its tail.</summary>
    /// <returns>The current mutation epoch.</returns>
    internal async Task<EventSequenceMutationEpoch?> ReadMutationEpoch() => (await _sequence.GetState())?.MutationEpoch;

    /// <summary>
    /// Folds one subscription through a captured committed tail.
    /// </summary>
    /// <param name="id">The subscription identifier.</param>
    /// <param name="observe">Optional callback for each folded position.</param>
    /// <returns>The tail and its folded lifecycle.</returns>
    /// <exception cref="InvalidOperationException">The committed history could not be read or the serializer is unavailable.</exception>
    internal async Task<Committed> Read(
        EventStoreSubscriptionId id,
        Action<EventSequenceNumber, EventStoreSubscriptionLifecycle>? observe = null)
    {
        var tail = await TailOf(id);
        if (!tail.IsActualValue)
        {
            return new(tail, new EventStoreSubscriptionLifecycle.NotLive([]));
        }

        var events = new List<AppendedEvent>();
        using var cursor = await _sequence.GetRange(EventSequenceNumber.First, tail, eventSourceId: id.Value, eventTypes: EventStoreSubscriptionProvenance.ScopeTypes);
        while (await cursor.MoveNext())
        {
            events.AddRange(cursor.Current);
        }

        if (events.LastOrDefault()?.Context.SequenceNumber != tail)
        {
            throw new InvalidOperationException($"The committed history of subscription '{id}' could not be read through sequence number '{tail}'.");
        }

        return new(tail, EventStoreSubscriptionLifecycle.Fold(events, serializer ?? throw new InvalidOperationException("The event serializer is unavailable."), proof, observe));
    }

    /// <summary>
    /// Finds subscription identifiers with intact lifecycle events.
    /// </summary>
    /// <returns>The identifiers found at the captured system tail.</returns>
    internal async Task<IReadOnlyCollection<EventStoreSubscriptionId>> Discover()
    {
        var tail = await _sequence.GetTailSequenceNumber();
        HashSet<EventStoreSubscriptionId> ids = [];
        if (!tail.IsActualValue)
        {
            return ids;
        }

        // Rows still seed discovery and the source-specific cleanup reminder survives deletion of a row whose source was erased.
        using var cursor = await _sequence.GetRange(EventSequenceNumber.First, tail, eventTypes: _lifecycleTypes);
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                ids.Add(new EventStoreSubscriptionId(@event.Context.EventSourceId.Value));
            }
        }

        return ids;
    }

    /// <summary>
    /// The lifecycle and the committed position through which it was folded.
    /// </summary>
    /// <param name="Tail">The last committed lifecycle position.</param>
    /// <param name="Lifecycle">The folded lifecycle.</param>
    internal sealed record Committed(EventSequenceNumber Tail, EventStoreSubscriptionLifecycle Lifecycle)
    {
        /// <summary>
        /// Gets the definition when the committed lifecycle is live.
        /// </summary>
        internal EventStoreSubscriptionDefinition? Definition => (Lifecycle as EventStoreSubscriptionLifecycle.Live)?.Definition;
    }
}
