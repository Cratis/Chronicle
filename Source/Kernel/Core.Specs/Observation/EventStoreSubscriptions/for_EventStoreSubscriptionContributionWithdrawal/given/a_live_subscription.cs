// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionWithdrawal.given;

public abstract class a_live_subscription : Specification
{
    protected static readonly EventType _legacy = new("legacy", 1);
    static readonly EventType _first = new("first", 1);

    private protected static EventStoreSubscriptionLifecycle.Live Live(EventType[]? legacy, params string[] owners) =>
        new(new EventStoreSubscriptionDefinition("subscription", "source", [.. legacy ?? [], _first]), 1, [])
        {
            LegacyEventTypes = legacy,
            Contributions = owners.ToDictionary(owner => new EventStoreSubscriptionContributor(null, owner), _ => (IReadOnlyCollection<EventType>)[_first])
        };
}
