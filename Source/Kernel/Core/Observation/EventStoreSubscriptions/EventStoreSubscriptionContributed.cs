// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the event for one owner contributing the event types it needs to an event store subscription.
/// </summary>
/// <param name="Owner">The opaque identifier the contributing client chose for itself. It is unique within <paramref name="Contributor"/>.</param>
/// <param name="Contributor">The authenticated principal that contributed, or null when store entitlements are not enforced.</param>
/// <param name="SourceEventStore">The source event store whose outbox to subscribe to.</param>
/// <param name="EventTypes">The event types this owner needs. It replaces the owner's previous contribution.</param>
[EventType, AllEventStores]
public record EventStoreSubscriptionContributed(
    string Owner,
    PrincipalKey? Contributor,
    EventStoreName SourceEventStore,
    IEnumerable<EventType> EventTypes)
{
    /// <summary>
    /// Gets the generation delivery policy this contribution requires.
    /// </summary>
    public EventGenerationDelivery GenerationDelivery { get; init; } = EventGenerationDelivery.Compatibility;

    /// <summary>
    /// Gets the named-tag filter this contribution requires. Empty means every event of the contributed types.
    /// </summary>
    public IEnumerable<EventStoreSubscriptionTag> NamedTags { get; init; } = [];
}
