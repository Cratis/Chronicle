// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Decides how a registration of an existing event store subscription combines with the definition already held.
/// A registration never narrows the event types: a type is dropped only by removing the subscription.
/// </summary>
internal static class EventStoreSubscriptionDefinitionWidening
{
    /// <summary>
    /// Combines the incoming definition with the existing one, keeping every event type the existing one lists.
    /// </summary>
    /// <param name="existing">The definition held, if any.</param>
    /// <param name="incoming">The definition being registered.</param>
    /// <returns>The incoming definition, widened with the existing event types the incoming one omits. A different source event store or generation delivery is a deliberate redefinition and returns the incoming definition as it is.</returns>
    internal static EventStoreSubscriptionDefinition Widen(EventStoreSubscriptionDefinition? existing, EventStoreSubscriptionDefinition incoming)
    {
        if (existing is null || IsRedefinition(existing, incoming))
        {
            return incoming;
        }

        return incoming with { EventTypes = [.. incoming.EventTypes, .. Omitted(existing, incoming)] };
    }

    /// <summary>
    /// Gets the event types of the existing definition that <see cref="Widen"/> retains because the incoming one omits them.
    /// </summary>
    /// <param name="existing">The definition held, if any.</param>
    /// <param name="incoming">The definition being registered.</param>
    /// <returns>The retained event types; empty when nothing is retained.</returns>
    internal static EventType[] Omitted(EventStoreSubscriptionDefinition? existing, EventStoreSubscriptionDefinition incoming)
    {
        if (existing is null || IsRedefinition(existing, incoming))
        {
            return [];
        }

        var incomingIds = incoming.EventTypes.Select(eventType => eventType.Id).ToHashSet();
        return [.. existing.EventTypes.Where(eventType => !incomingIds.Contains(eventType.Id))];
    }

    /// <summary>
    /// Gets whether the held definition equals the incoming registration exactly, so registering it again changes nothing.
    /// A registration that merely lists a subset is not the same: the held definition may be about to be removed, and the
    /// registration must then recreate it.
    /// </summary>
    /// <param name="existing">The definition held.</param>
    /// <param name="incoming">The definition being registered.</param>
    /// <returns>True when source, generation delivery, tags and the set of event types are all equal.</returns>
    internal static bool IsSameRegistration(EventStoreSubscriptionDefinition existing, EventStoreSubscriptionDefinition incoming) =>
        !IsRedefinition(existing, incoming) &&
        existing.NamedTags.ToHashSet().SetEquals(incoming.NamedTags) &&
        existing.EventTypes.ToHashSet().SetEquals(incoming.EventTypes);

    static bool IsRedefinition(EventStoreSubscriptionDefinition existing, EventStoreSubscriptionDefinition incoming) =>
        existing.SourceEventStore != incoming.SourceEventStore || existing.GenerationDelivery != incoming.GenerationDelivery;
}
