// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionWithdrawal.when_choosing_events;

public class for_an_owner_without_a_contribution : given.a_live_subscription
{
    IReadOnlyList<object> _events;

    void Because() => _events = EventStoreSubscriptionContributionWithdrawal.EventsFor(Live([], "one"), new(null, "someone-else"));

    [Fact] void should_append_no_facts() => _events.ShouldBeEmpty();
}
