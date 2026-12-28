// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

public class with_a_pin_at_a_conflicting_generation : given.a_live_contribution
{
    void Because() => _verdict = EventStoreSubscriptionContributionCompatibility.Decide(
        LiveWith(_first) with { Definition = new EventStoreSubscriptionDefinition("subscription", "source", [_first]) { GenerationDelivery = EventGenerationDelivery.Pinned } },
        Contribution(types: new EventType("first", 2)) with { GenerationDelivery = EventGenerationDelivery.Pinned });

    [Fact] void should_refuse_the_conflicting_pin() => _verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.ConflictingPin);
}
