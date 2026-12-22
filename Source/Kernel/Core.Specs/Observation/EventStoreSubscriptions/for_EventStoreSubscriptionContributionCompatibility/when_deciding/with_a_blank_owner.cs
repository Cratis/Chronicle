// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility.when_deciding;

[PerFactSpecificationLifecycle]
public class with_a_blank_owner : Specification
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void should_refuse_the_blank_owner(string owner)
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(new EventStoreSubscriptionLifecycle.NotLive([]), new(owner, null, "source", [new("first", 1)]));

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.InvalidOwner);
    }
}
