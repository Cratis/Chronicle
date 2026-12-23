// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Compares a committed or published subscription policy against another registration.
/// </summary>
internal static class EventStoreSubscriptionCoverage
{
    /// <summary>
    /// Checks whether an available definition delivers everything the caller requested.
    /// </summary>
    /// <param name="available">The available policy.</param>
    /// <param name="requested">The requested policy.</param>
    /// <returns>Whether the available policy covers the request.</returns>
    internal static bool Covers(EventStoreSubscriptionDefinition? available, EventStoreSubscriptionDefinition requested)
    {
        if (available is null || available.SourceEventStore != requested.SourceEventStore ||
            available.GenerationDelivery != requested.GenerationDelivery || !available.NamedTags.ToHashSet().SetEquals(requested.NamedTags))
        {
            return false;
        }

        return requested.GenerationDelivery == EventGenerationDelivery.Pinned
            ? available.EventTypes.ToHashSet().IsSupersetOf(requested.EventTypes)
            : available.EventTypes.Select(type => type.Id).ToHashSet().IsSupersetOf(requested.EventTypes.Select(type => type.Id));
    }

    /// <summary>
    /// Checks whether two definitions deliver the same events, whoever created them.
    /// </summary>
    /// <param name="first">The first policy.</param>
    /// <param name="second">The second policy.</param>
    /// <returns>Whether the policies are the same.</returns>
    internal static bool IsSamePolicy(EventStoreSubscriptionDefinition first, EventStoreSubscriptionDefinition second) =>
        Covers(first, second) && Covers(second, first);

    /// <summary>
    /// Checks whether the published definition is the same as the committed one.
    /// </summary>
    /// <param name="stored">The published policy.</param>
    /// <param name="committed">The committed policy.</param>
    /// <returns>Whether the policies match.</returns>
    internal static bool Matches(EventStoreSubscriptionDefinition? stored, EventStoreSubscriptionDefinition? committed) =>
        committed is null
            ? stored is null
            : stored is not null && stored.SourceEventStore == committed.SourceEventStore && stored.GenerationDelivery == committed.GenerationDelivery &&
                stored.Creator == committed.Creator && stored.EventTypes.ToHashSet().SetEquals(committed.EventTypes) && stored.NamedTags.ToHashSet().SetEquals(committed.NamedTags);
}
