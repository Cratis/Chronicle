// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.given;

public abstract class a_live_contribution : Specification
{
    protected static readonly EventType _first = new("first", 1);
    protected static readonly EventType _second = new("second", 1);
    private protected EventStoreSubscriptionContributionCompatibility.Verdict _verdict;

    private protected static EventStoreSubscriptionLifecycle.Live LiveWith(params EventType[] types) =>
        new(new EventStoreSubscriptionDefinition("subscription", "source", types), 1, [])
        {
            LegacyEventTypes = [],
            Contributions = new Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>> { [new(null, "owner")] = types }
        };

    private protected static EventStoreSubscriptionContributed Contribution(string source = "source", params EventType[] types) =>
        new("owner", null, source, types.Length == 0 ? [_second] : types);
}
