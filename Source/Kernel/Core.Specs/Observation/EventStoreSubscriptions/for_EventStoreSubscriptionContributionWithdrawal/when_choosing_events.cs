// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionWithdrawal;

public class when_choosing_events : Specification
{
    static readonly EventType _legacy = new("legacy", 1);
    static readonly EventType _first = new("first", 1);

    static EventStoreSubscriptionLifecycle.Live Live(EventType[]? legacy, params string[] owners) =>
        new(new EventStoreSubscriptionDefinition("subscription", "source", legacy is { Length: 0 } ? [] : [.. legacy ?? [], _first]), 1, [])
        {
            LegacyEventTypes = legacy,
            Contributions = owners.ToDictionary(owner => new EventStoreSubscriptionContributor(null, owner), _ => (IReadOnlyCollection<EventType>)[_first])
        };

    [Fact]
    void should_remove_the_subscription_in_the_same_append_when_the_last_contribution_goes()
    {
        var events = EventStoreSubscriptionContributionWithdrawal.EventsFor(Live(null, "one"), new(null, "one"));

        events.Select(_ => _.GetType()).ShouldEqual([typeof(EventStoreSubscriptionContributionWithdrawn), typeof(EventStoreSubscriptionRemoved)]);
    }

    [Theory]
    [InlineData("legacy types")]
    [InlineData("legacy wildcard")]
    [InlineData("another contribution")]
    public void should_only_withdraw_while_a_registration_remains(string remaining)
    {
        var live = remaining switch
        {
            "legacy types" => Live([_legacy], "one"),
            "legacy wildcard" => Live([], "one"),
            _ => Live(null, "one", "two")
        };

        var events = EventStoreSubscriptionContributionWithdrawal.EventsFor(live, new(null, "one"));

        events.Select(_ => _.GetType()).ShouldEqual([typeof(EventStoreSubscriptionContributionWithdrawn)]);
    }

    [Fact]
    void should_append_nothing_for_an_owner_that_has_no_contribution()
    {
        EventStoreSubscriptionContributionWithdrawal.EventsFor(Live([], "one"), new(null, "someone-else")).ShouldBeEmpty();
    }
}
