// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

public class with_different_generation_delivery : given.a_live_contribution
{
    void Because() => _verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution() with { GenerationDelivery = EventGenerationDelivery.Pinned });

    [Fact] void should_refuse_the_constrained_contribution() => _verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.Constrained);
    [Fact] void should_report_the_generation_delivery_constraint() => _verdict.Constraints.ShouldContainOnly(EventStoreSubscriptionConstraint.GenerationDelivery);
}
