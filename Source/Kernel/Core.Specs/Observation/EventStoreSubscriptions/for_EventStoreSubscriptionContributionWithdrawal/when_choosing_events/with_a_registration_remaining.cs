// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionWithdrawal.when_choosing_events;

[PerFactSpecificationLifecycle]
public class with_a_registration_remaining : given.a_live_subscription
{
    [Theory]
    [InlineData("legacy types")]
    [InlineData("empty legacy registration")]
    [InlineData("another contribution")]
    public void should_append_only_the_withdrawal(string remaining)
    {
        var live = remaining switch
        {
            "legacy types" => Live([_legacy], "one"),
            "empty legacy registration" => Live([], "one"),
            _ => Live(null, "one", "two")
        };

        var events = EventStoreSubscriptionContributionWithdrawal.EventsFor(live, new(null, "one"));

        events.Select(fact => fact.GetType()).ShouldEqual([typeof(EventStoreSubscriptionContributionWithdrawn)]);
    }
}
