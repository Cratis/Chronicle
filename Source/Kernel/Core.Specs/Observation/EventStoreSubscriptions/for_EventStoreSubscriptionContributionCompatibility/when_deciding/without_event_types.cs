// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

public class without_event_types : given.a_live_contribution
{
    void Because() => _verdict = EventStoreSubscriptionContributionCompatibility.Decide(new EventStoreSubscriptionLifecycle.NotLive([]), new("owner", null, "source", []));

    [Fact] void should_refuse_the_empty_contribution() => _verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.NoEventTypes);
}
