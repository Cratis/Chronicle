// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

public class with_the_owners_existing_set : given.a_live_contribution
{
    void Because() => _verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution(types: _first));

    [Fact] void should_only_touch_the_registration() => _verdict.Action.ShouldEqual(EventStoreSubscriptionContributionCompatibility.Decision.Covered);
}
