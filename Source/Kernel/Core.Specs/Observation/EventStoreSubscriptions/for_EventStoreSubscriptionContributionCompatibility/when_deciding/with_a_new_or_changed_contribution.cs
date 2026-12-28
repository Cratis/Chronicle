// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

[PerFactSpecificationLifecycle]
public class with_a_new_or_changed_contribution : given.a_live_contribution
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_append_the_contribution(bool already_live)
    {
        EventStoreSubscriptionLifecycle lifecycle = already_live ? LiveWith(_first) : new EventStoreSubscriptionLifecycle.NotLive([]);

        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(lifecycle, Contribution(types: _second));

        verdict.Action.ShouldEqual(EventStoreSubscriptionContributionCompatibility.Decision.Append);
    }
}
