// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the event for an event store subscription that has been added.
/// </summary>
/// <param name="SourceEventStore">The source event store whose outbox to subscribe to.</param>
/// <param name="EventTypes">The event types the subscription observes.</param>
[EventType, AllEventStores]
public record EventStoreSubscriptionAdded(
    EventStoreName SourceEventStore,
    IEnumerable<EventType> EventTypes)
{
    /// <summary>
    /// Gets the generation delivery policy for this registration.
    /// </summary>
    public EventGenerationDelivery GenerationDelivery { get; init; } = EventGenerationDelivery.Compatibility;

    /// <summary>
    /// Gets the named-tag filter of the subscription. Empty means every event of the subscribed types.
    /// </summary>
    public IEnumerable<EventStoreSubscriptionTag> NamedTags { get; init; } = [];

    /// <summary>
    /// Gets the authenticated principal that created the subscription. Only honored when <see cref="Proof"/> verifies.
    /// </summary>
    public PrincipalKey? Creator { get; init; }

    /// <summary>
    /// Gets the kernel proof that binds this registration, including its creator, to its slot in the system event sequence.
    /// </summary>
    public string? Proof { get; init; }
}
