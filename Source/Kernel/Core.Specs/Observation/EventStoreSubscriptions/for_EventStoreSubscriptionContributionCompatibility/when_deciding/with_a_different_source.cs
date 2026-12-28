// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

public class with_a_different_source : given.a_live_contribution
{
    void Because() => _verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution(source: "other"));

    [Fact] void should_refuse_another_source_for_the_live_identifier() => _verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
}
