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
    static readonly EventTypeId _contributed = typeof(EventStoreSubscriptionContributed).GetEventType().Id;
    static readonly EventTypeId _contributionWithdrawn = typeof(EventStoreSubscriptionContributionWithdrawn).GetEventType().Id;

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
            else if (type == _contributed)
            {
                var contributed = redacted ? null : Read<EventStoreSubscriptionContributed>(@event, serializer, _ => _.SourceEventStore is not null && _.EventTypes is not null && _.Owner is not null);
                result = ApplyContribution(result as Live, contributed, context, historicSources);
            }
            else if (type == _contributionWithdrawn)
            {
                var withdrawn = redacted ? null : Read<EventStoreSubscriptionContributionWithdrawn>(@event, serializer, _ => _.Owner is not null);
                result = ApplyWithdrawal(result, withdrawn);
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
        return originalType == _added || originalType == _removed || originalType == _contributed || originalType == _contributionWithdrawn;
    }

    static EventStoreSubscriptionLifecycle ApplyRegistration(Live? current, EventStoreSubscriptionAdded? added, EventContext context, EventSequenceNumber predecessor, IKernelEventProof? proof, HashSet<EventStoreName> historicSources)
    {
        if (added is null)
        {
            // An erased registration is a barrier, not a reason to reinstate an earlier policy.
            return new Blocked([]);
        }

        historicSources.Add(added.SourceEventStore);
        var incoming = ToDefinition(added, context, predecessor, proof);
        if (current is not null && current.Definition.SourceEventStore == incoming.SourceEventStore && current.Definition.GenerationDelivery == incoming.GenerationDelivery
            && (current.Contributions.Count == 0 || SameShape(current.Definition, incoming)))
        {
            // The same subscription: the registration widens what is already there and the contributions stay.
            var legacy = EventStoreSubscriptionDefinitionWidening.Widen(current.LegacyDefinition, incoming).EventTypes.ToArray();
            return new Live(incoming with { EventTypes = Effective(legacy, current.Contributions) }, current.LifetimeStart, [])
            {
                HasRecordedCreator = added.Creator is not null,
                LastRegistrationPosition = context.SequenceNumber,
                LegacyEventTypes = legacy,
                Contributions = current.Contributions
            };
        }

        // A different shape replaces the definition, and the contributions that belonged to the old one with it.
        return new Live(incoming, current?.LifetimeStart ?? context.SequenceNumber, [])
        {
            HasRecordedCreator = added.Creator is not null,
            LastRegistrationPosition = context.SequenceNumber,
            LegacyEventTypes = incoming.EventTypes.ToArray()
        };
    }

    static EventStoreSubscriptionLifecycle ApplyContribution(Live? current, EventStoreSubscriptionContributed? contributed, EventContext context, HashSet<EventStoreName> historicSources)
    {
        if (contributed is null)
        {
            // An erased contribution is a barrier: the owner, and so what it contributed, cannot be known.
            return new Blocked([]);
        }

        historicSources.Add(contributed.SourceEventStore);
        var types = contributed.EventTypes.ToArray();
        if (types.Length == 0)
        {
            // An empty contribution is invalid, unlike a legacy registration with no event types.
            return new Blocked([]);
        }

        return ApplyContributionPolicy(current, contributed, context, types);
    }

    static Live ApplyContributionPolicy(Live? current, EventStoreSubscriptionContributed contributed, EventContext context, EventType[] types)
    {
        var contributor = new EventStoreSubscriptionContributor(contributed.Contributor, contributed.Owner);
        var definition = new EventStoreSubscriptionDefinition(new EventStoreSubscriptionId(context.EventSourceId.Value), contributed.SourceEventStore, types)
        {
            GenerationDelivery = contributed.GenerationDelivery,
            NamedTags = ToTags(contributed.NamedTags)
        };
        if (current is null)
        {
            return new Live(definition, context.SequenceNumber, []) { Contributions = new Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>> { [contributor] = types } };
        }

        if (!SameShape(current.Definition, definition))
        {
            // The command never writes this. A mismatching contribution is not part of the subscription.
            return current;
        }

        return With(current, new Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>>(current.Contributions) { [contributor] = types });
    }

    static EventStoreSubscriptionLifecycle ApplyWithdrawal(EventStoreSubscriptionLifecycle current, EventStoreSubscriptionContributionWithdrawn? withdrawn)
    {
        if (withdrawn is null)
        {
            return new Blocked([]);
        }

        if (current is not Live live)
        {
            return current;
        }

        var contributions = new Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>>(live.Contributions);
        contributions.Remove(new EventStoreSubscriptionContributor(withdrawn.Contributor, withdrawn.Owner));
        return live.LegacyEventTypes is null && contributions.Count == 0 ? new NotLive([]) : With(live, contributions);
    }

    static Live With(Live live, Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>> contributions) =>
        live with
        {
            Definition = live.Definition with { EventTypes = Effective(live.LegacyEventTypes, contributions) },
            Contributions = contributions
        };

    static EventType[] Effective(IReadOnlyCollection<EventType>? legacy, IReadOnlyDictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>> contributions) =>
        [.. (legacy ?? []).Concat(contributions.Values.SelectMany(_ => _)).Reverse().DistinctBy(type => type.Id).Reverse()];

    static bool SameShape(EventStoreSubscriptionDefinition left, EventStoreSubscriptionDefinition right) =>
        left.SourceEventStore == right.SourceEventStore && left.GenerationDelivery == right.GenerationDelivery && left.NamedTags.ToHashSet().SetEquals(right.NamedTags);

    static NamedTag[] ToTags(IEnumerable<EventStoreSubscriptionTag>? tags) =>
        [.. (tags ?? []).Select(tag => new NamedTag(new TagName(tag.Name), tag.Value))];

    static EventTypeId? OriginalType(AppendedEvent marker) =>
        ((IDictionary<string, object?>)marker.Content).TryGetValue(RedactionEventContent.OriginalEventTypeField, out var value) && value is string id
            ? new(id)
            : null;

    static T? Read<T>(AppendedEvent @event, IEventSerializer serializer, Func<T, bool> isIntact)
        where T : class
    {
        try
        {
            return serializer.Deserialize(@event) is T value && isIntact(value) ? value : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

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
            NamedTags = ToTags(added.NamedTags),
            Creator = EventStoreSubscriptionProvenance.VerifiedCreator(proof, context, predecessor, added)
        };

    /// <summary>
    /// An active subscription.
    /// </summary>
    /// <param name="Definition">The effective registration.</param>
    /// <param name="LifetimeStart">The sequence number of the first intact registration in this lifetime.</param>
    /// <param name="HistoricSources">Distinct sources from all intact registrations.</param>
    /// <remarks>
    /// <see cref="Definition"/> is always the legacy registered types together with the types of every live contribution.
    /// </remarks>
    internal sealed record Live(EventStoreSubscriptionDefinition Definition, EventSequenceNumber LifetimeStart, IReadOnlyCollection<EventStoreName> HistoricSources)
        : EventStoreSubscriptionLifecycle(HistoricSources)
    {
        /// <summary>
        /// Gets a value indicating whether the registration recorded a creator, even if it could not be verified.
        /// </summary>
        internal bool HasRecordedCreator { get; init; }

        /// <summary>
        /// Gets the event types registered by legacy <see cref="EventStoreSubscriptionAdded"/> events.
        /// Null means no legacy registration; an empty collection means a registration without event types.
        /// </summary>
        internal IReadOnlyCollection<EventType>? LegacyEventTypes { get; init; }

        /// <summary>
        /// Gets the legacy registration, without any event types supplied by contributions.
        /// </summary>
        internal EventStoreSubscriptionDefinition? LegacyDefinition =>
            LegacyEventTypes is { } types ? Definition with { EventTypes = types } : null;

        /// <summary>
        /// Gets the event types each live contributor needs.
        /// </summary>
        internal IReadOnlyDictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>> Contributions { get; init; } = new Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>>();

        /// <summary>
        /// Gets the position of the last intact legacy registration, if any.
        /// </summary>
        internal EventSequenceNumber? LastRegistrationPosition { get; init; }

        /// <summary>
        /// Checks whether the tail is an intact registration with no live contributions.
        /// </summary>
        /// <param name="tail">The committed tail.</param>
        /// <returns>Whether the registration can be withdrawn without affecting contributions.</returns>
        internal bool CanWithdrawRegistrationAt(EventSequenceNumber tail) => LastRegistrationPosition == tail && Contributions.Count == 0;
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
