// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Signs and verifies who created an event store subscription, bound to the slot of the registration event.
/// </summary>
internal static class EventStoreSubscriptionProvenance
{
    static readonly EventType _addedType = typeof(EventStoreSubscriptionAdded).GetEventType();

    /// <summary>
    /// Gets the event types that open or close a subscription's slots.
    /// </summary>
    internal static readonly EventType[] ScopeTypes =
    [
        _addedType,
        typeof(EventStoreSubscriptionRemoved).GetEventType(),
        typeof(EventStoreSubscriptionContributed).GetEventType(),
        typeof(EventStoreSubscriptionContributionWithdrawn).GetEventType(),
        new(GlobalEventTypes.Redaction, EventTypeGeneration.First)
    ];

    /// <summary>
    /// Builds the canonical body the proof covers. The proof field itself is excluded.
    /// </summary>
    /// <param name="subscription">The subscription identifier, which is the event source.</param>
    /// <param name="event">The registration.</param>
    /// <returns>The canonical body.</returns>
    internal static string Body(EventSourceId subscription, EventStoreSubscriptionAdded @event) =>
        JsonSerializer.Serialize(new object?[]
        {
            subscription.Value,
            @event.SourceEventStore.Value,
            @event.EventTypes.Select(_ => $"{_.Id.Value}+{_.Generation.Value}").ToArray(),
            (int)@event.GenerationDelivery,
            (@event.NamedTags ?? []).Select(_ => new[] { _.Name, _.Value }).ToArray(),
            @event.Creator is { } creator ? new object[] { creator.Issuer, creator.Subject, creator.IsClient } : null
        });

    /// <summary>
    /// Signs a registration for its slot.
    /// </summary>
    /// <param name="proof">The proof service.</param>
    /// <param name="eventStore">The event store that holds the registration.</param>
    /// <param name="namespace">The namespace of the system event sequence.</param>
    /// <param name="subscription">The subscription identifier.</param>
    /// <param name="predecessor">The committed predecessor of the subscription in the system sequence.</param>
    /// <param name="event">The registration to sign.</param>
    /// <returns>The registration carrying its proof.</returns>
    internal static EventStoreSubscriptionAdded Sign(
        IKernelEventProof proof,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSourceId subscription,
        EventSequenceNumber predecessor,
        EventStoreSubscriptionAdded @event) =>
        @event with { Proof = proof.Sign(eventStore, @namespace, EventSequenceId.System, _addedType, subscription, predecessor, Body(subscription, @event)) };

    /// <summary>
    /// Gets the creator of a registration, only when its proof verifies for the slot it was read from.
    /// </summary>
    /// <param name="proof">The proof service.</param>
    /// <param name="context">The context the registration was read with.</param>
    /// <param name="predecessor">The predecessor of the registration in its sequence.</param>
    /// <param name="event">The registration.</param>
    /// <returns>The proven creator, or null when there is none or it cannot be proven.</returns>
    internal static Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionCreator? VerifiedCreator(
        IKernelEventProof? proof,
        EventContext context,
        EventSequenceNumber predecessor,
        EventStoreSubscriptionAdded @event)
    {
        if (proof is null || @event.Creator is not { } creator || creator.IsUnidentified || string.IsNullOrWhiteSpace(creator.Subject))
        {
            return null;
        }

        if (string.IsNullOrEmpty(@event.Proof) || context.EventType.Id != _addedType.Id)
        {
            return null;
        }

        return proof.Verify(context.EventStore, context.Namespace, EventSequenceId.System, _addedType, context.EventSourceId, predecessor, Body(context.EventSourceId, @event), @event.Proof)
            ? new(creator.Issuer, creator.Subject, creator.IsClient)
            : null;
    }

    /// <summary>
    /// Finds the last registration, removal or redaction marker of a subscription at or before a sequence number. Signing and
    /// verification both use this one lookup. Redaction keeps an event's position and changes only its type, and the marker type
    /// is part of the lookup, so the position a proof binds to stays the same after the event it names is redacted.
    /// </summary>
    /// <param name="sequence">The system event sequence storage.</param>
    /// <param name="subscription">The subscription identifier.</param>
    /// <param name="until">The last sequence number to consider, or <see cref="EventSequenceNumber.BeforeFirst"/> for none.</param>
    /// <returns>The event, or null when there is none.</returns>
    internal static async Task<AppendedEvent?> LastBefore(IEventSequenceStorage sequence, EventSourceId subscription, EventSequenceNumber until)
    {
        if (!until.IsActualValue)
        {
            return null;
        }

        using var cursor = await sequence.GetWindow(EventSequenceNumber.First, until, 1, true, subscription, eventTypes: ScopeTypes);
        while (await cursor.MoveNext())
        {
            var found = cursor.Current.FirstOrDefault();
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the sequence number a registration read at <paramref name="current"/> was signed against.
    /// </summary>
    /// <param name="sequence">The system event sequence storage.</param>
    /// <param name="subscription">The subscription identifier.</param>
    /// <param name="current">The sequence number of the event being read.</param>
    /// <returns>The predecessor, or <see cref="EventSequenceNumber.BeforeFirst"/> when there is none.</returns>
    internal static async Task<EventSequenceNumber> PredecessorOf(IEventSequenceStorage sequence, EventSourceId subscription, EventSequenceNumber current)
    {
        if (!current.IsActualValue || current == EventSequenceNumber.First)
        {
            return EventSequenceNumber.BeforeFirst;
        }

        var found = await LastBefore(sequence, subscription, current - 1);
        return found?.Context.SequenceNumber ?? EventSequenceNumber.BeforeFirst;
    }

    /// <summary>
    /// Gets the committed tail of a subscription's registrations, removals and redaction markers, which a new registration is signed against.
    /// </summary>
    /// <param name="sequence">The system event sequence storage.</param>
    /// <param name="subscription">The subscription identifier.</param>
    /// <returns>The tail, or <see cref="EventSequenceNumber.BeforeFirst"/> when there is none.</returns>
    internal static async Task<EventSequenceNumber> TailOf(IEventSequenceStorage sequence, EventSourceId subscription)
    {
        var found = await LastBefore(sequence, subscription, await sequence.GetTailSequenceNumber());
        return found?.Context.SequenceNumber ?? EventSequenceNumber.BeforeFirst;
    }

    /// <summary>
    /// Gets the creator proven by the latest committed registration of a subscription.
    /// </summary>
    /// <param name="proof">The proof service.</param>
    /// <param name="serializer">The event serializer.</param>
    /// <param name="sequence">The system event sequence storage.</param>
    /// <param name="eventStore">The event store that holds the registration.</param>
    /// <param name="namespace">The namespace of the system event sequence.</param>
    /// <param name="subscription">The subscription identifier.</param>
    /// <returns>The proven creator, or null when the latest committed state carries none.</returns>
    internal static async Task<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionCreator?> CommittedCreator(
        IKernelEventProof proof,
        IEventSerializer serializer,
        IEventSequenceStorage sequence,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSourceId subscription)
    {
        var last = await LastBefore(sequence, subscription, await sequence.GetTailSequenceNumber());
        if (last is null || last.Context.EventType.Id != _addedType.Id || serializer.Deserialize(last) is not EventStoreSubscriptionAdded added)
        {
            return null;
        }

        var predecessor = await PredecessorOf(sequence, subscription, last.Context.SequenceNumber);
        return VerifiedCreator(proof, last.Context with { EventStore = eventStore, Namespace = @namespace }, predecessor, added);
    }
}
