// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Combines registrations within a subscription lifetime.
/// </summary>
internal static class EventStoreSubscriptionDefinitionWidening
{
    /// <summary>
    /// Keeps the existing types that the incoming registration omits. A source or delivery mode change replaces the definition.
    /// </summary>
    /// <param name="existing">The current definition, if any.</param>
    /// <param name="incoming">The incoming definition, which supplies the generation for types it lists.</param>
    /// <returns>The effective definition.</returns>
    internal static EventStoreSubscriptionDefinition Widen(EventStoreSubscriptionDefinition? existing, EventStoreSubscriptionDefinition incoming)
    {
        if (existing is null || existing.SourceEventStore != incoming.SourceEventStore || existing.GenerationDelivery != incoming.GenerationDelivery)
        {
            return incoming;
        }

        var incomingIds = incoming.EventTypes.Select(type => type.Id).ToHashSet();
        var widened = incoming.EventTypes
            .Concat(existing.EventTypes.Where(type => !incomingIds.Contains(type.Id)))
            .DistinctBy(type => (type.Id, type.Generation));
        return incoming with { EventTypes = [.. widened] };
    }
}
