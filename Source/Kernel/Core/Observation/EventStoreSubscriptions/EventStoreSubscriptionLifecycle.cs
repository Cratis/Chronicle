// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// The result of folding one subscription's committed lifecycle events.
/// </summary>
/// <param name="HistoricSources">Distinct sources from all intact registrations, including closed lifetimes.</param>
internal abstract record EventStoreSubscriptionLifecycle(IReadOnlyCollection<EventStoreName> HistoricSources)
{
    static readonly EventTypeId _added = typeof(EventStoreSubscriptionAdded).GetEventType().Id;
    static readonly EventTypeId _removed = typeof(EventStoreSubscriptionRemoved).GetEventType().Id;

    /// <summary>
    /// Folds one subscription's scoped events in ascending sequence order, without reading or publishing state.
    /// </summary>
    /// <param name="events">The ordered history for one subscription, scoped to <see cref="EventStoreSubscriptionProvenance.ScopeTypes"/>.</param>
    /// <param name="serializer">The serializer for intact registration content.</param>
    /// <param name="proof">The proof service, or null when creator verification is disabled.</param>
    /// <param name="observe">Optional observer of the lifecycle at each committed position.</param>
    /// <returns>The effective lifecycle and its historic sources.</returns>
    internal static EventStoreSubscriptionLifecycle Fold(
        IEnumerable<AppendedEvent> events,
        IEventSerializer serializer,
        IKernelEventProof? proof = null,
        Action<EventSequenceNumber, EventStoreSubscriptionLifecycle>? observe = null)
    {
        var historicSources = new HashSet<EventStoreName>();
        EventStoreSubscriptionLifecycle result = new NotLive([]);
        var predecessor = EventSequenceNumber.BeforeFirst;
        foreach (var @event in events)
        {
            var context = @event.Context;
            var redacted = context.EventType.Id == GlobalEventTypes.Redaction;
            var type = redacted ? OriginalType(@event) : context.EventType.Id;
            if (type == _added)
            {
                var added = redacted ? null : ReadAdded(@event, serializer);
                result = ApplyRegistration(result as Live, added, context, predecessor, proof, historicSources);
            }
            else if (type == _removed)
            {
                result = new NotLive([]);
            }

            // Even an unrelated marker was in the scoped history used when signing the next registration.
            predecessor = context.SequenceNumber;
            observe?.Invoke(predecessor, result);
        }

        return result with { HistoricSources = [.. historicSources] };
    }

    /// <summary>
    /// Identifies a lifecycle event, including a redacted registration.
    /// </summary>
    /// <param name="event">The event to check.</param>
    /// <returns>Whether this event concerns a subscription lifecycle.</returns>
    internal static bool IsRegistrationEvent(AppendedEvent @event)
    {
        var type = @event.Context.EventType.Id;
        var originalType = type == GlobalEventTypes.Redaction ? OriginalType(@event) : type;
        return originalType == _added || originalType == _removed;
    }

    static EventStoreSubscriptionLifecycle ApplyRegistration(Live? current, EventStoreSubscriptionAdded? added, EventContext context, EventSequenceNumber predecessor, IKernelEventProof? proof, HashSet<EventStoreName> historicSources)
    {
        if (added is null)
        {
            // An erased registration is a barrier, not a reason to reinstate an earlier policy.
            return new Blocked([]);
        }

        historicSources.Add(added.SourceEventStore);
        var definition = EventStoreSubscriptionDefinitionWidening.Widen(current?.Definition, ToDefinition(added, context, predecessor, proof));
        return new Live(definition, current?.LifetimeStart ?? context.SequenceNumber, []) { HasRecordedCreator = added.Creator is not null };
    }

    static EventTypeId? OriginalType(AppendedEvent marker) =>
        ((IDictionary<string, object?>)marker.Content).TryGetValue(RedactionEventContent.OriginalEventTypeField, out var value) && value is string id
            ? new(id)
            : null;

    static EventStoreSubscriptionAdded? ReadAdded(AppendedEvent @event, IEventSerializer serializer)
    {
        try
        {
            return serializer.Deserialize(@event) is EventStoreSubscriptionAdded { SourceEventStore: not null, EventTypes: not null } added ? added : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static EventStoreSubscriptionDefinition ToDefinition(EventStoreSubscriptionAdded added, EventContext context, EventSequenceNumber predecessor, IKernelEventProof? proof) =>
        new(new EventStoreSubscriptionId(context.EventSourceId.Value), added.SourceEventStore, added.EventTypes)
        {
            GenerationDelivery = added.GenerationDelivery,
            NamedTags = (added.NamedTags ?? []).Select(tag => new NamedTag(new TagName(tag.Name), tag.Value)).ToArray(),
            Creator = EventStoreSubscriptionProvenance.VerifiedCreator(proof, context, predecessor, added)
        };

    /// <summary>
    /// An active subscription.
    /// </summary>
    /// <param name="Definition">The effective registration.</param>
    /// <param name="LifetimeStart">The sequence number of the first intact registration in this lifetime.</param>
    /// <param name="HistoricSources">Distinct sources from all intact registrations.</param>
    internal sealed record Live(EventStoreSubscriptionDefinition Definition, EventSequenceNumber LifetimeStart, IReadOnlyCollection<EventStoreName> HistoricSources)
        : EventStoreSubscriptionLifecycle(HistoricSources)
    {
        /// <summary>
        /// Gets a value indicating whether the registration recorded a creator, even if it could not be verified.
        /// </summary>
        internal bool HasRecordedCreator { get; init; }
    }

    /// <summary>
    /// No subscription is active.
    /// </summary>
    /// <param name="HistoricSources">Distinct sources from all intact registrations.</param>
    internal sealed record NotLive(IReadOnlyCollection<EventStoreName> HistoricSources) : EventStoreSubscriptionLifecycle(HistoricSources);

    /// <summary>
    /// The last registration was erased or unreadable. No definition may be used until a later intact registration.
    /// </summary>
    /// <param name="HistoricSources">Distinct sources from all intact registrations.</param>
    internal sealed record Blocked(IReadOnlyCollection<EventStoreName> HistoricSources) : EventStoreSubscriptionLifecycle(HistoricSources);
}
