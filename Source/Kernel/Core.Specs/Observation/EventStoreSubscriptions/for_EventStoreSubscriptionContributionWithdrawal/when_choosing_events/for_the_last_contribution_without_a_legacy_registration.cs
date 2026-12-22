// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionWithdrawal.when_choosing_events;

public class for_the_last_contribution_without_a_legacy_registration : given.a_live_subscription
{
    IReadOnlyList<object> _events;

    void Because() => _events = EventStoreSubscriptionContributionWithdrawal.EventsFor(Live(null, "one"), new(null, "one"));

    [Fact] void should_append_the_withdrawal_and_removal_together() => _events.Select(fact => fact.GetType()).ShouldEqual([typeof(EventStoreSubscriptionContributionWithdrawn), typeof(EventStoreSubscriptionRemoved)]);
}
