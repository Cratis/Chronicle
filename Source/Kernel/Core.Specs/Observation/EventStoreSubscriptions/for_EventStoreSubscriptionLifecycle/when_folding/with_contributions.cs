// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

[PerFactSpecificationLifecycle]
public class with_contributions : given.a_subscription_history
{
    static readonly EventType _legacy = new("legacy", 1);
    static readonly EventType _first = new("first", 1);
    static readonly EventType _second = new("second", 1);

    [Fact]
    void should_deliver_the_union_of_the_owners()
    {
        var live = Fold(Contributed(12, "one", _first), Contributed(13, "two", _second));

        live.Definition.EventTypes.ShouldContainOnly(_first, _second);
        live.LifetimeStart.ShouldEqual((EventSequenceNumber)12);
    }

    [Fact]
    void should_deliver_the_legacy_types_and_the_remaining_contributions_after_a_withdrawal()
    {
        var live = Fold(
            Added(10, new("source", [_legacy])),
            Contributed(12, "one", _first),
            Contributed(13, "two", _second),
            Withdrawn(14, "one"));

        live.Definition.EventTypes.ShouldContainOnly(_legacy, _second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_preserve_a_legacy_wildcard_when_contributing_or_withdrawing(bool withdrawn)
    {
        var events = new List<AppendedEvent> { Added(10, new("source", [])), Contributed(12, "one", _first) };
        if (withdrawn)
        {
            events.Add(Withdrawn(13, "one"));
        }

        Fold([.. events]).Definition.EventTypes.ShouldBeEmpty();
    }

    [Fact]
    void should_replace_what_the_owner_contributed_before()
    {
        var live = Fold(Contributed(12, "one", _first), Contributed(13, "two", _second), Contributed(14, "one", _legacy));

        live.Definition.EventTypes.ShouldContainOnly(_legacy, _second);
    }

    [Fact]
    void should_keep_the_contributions_when_a_legacy_registration_of_the_same_shape_widens()
    {
        var live = Fold(Contributed(12, "one", _first), Added(13, new("source", [_legacy])));

        live.Definition.EventTypes.ShouldContainOnly(_first, _legacy);
    }

    [Fact]
    void should_drop_the_contributions_when_a_legacy_registration_has_a_different_shape()
    {
        var live = Fold(Contributed(12, "one", _first), Added(13, new("other", [_legacy])));

        live.Definition.EventTypes.ShouldContainOnly(_legacy);
    }

    [Fact]
    void should_not_be_live_after_the_last_contribution_is_withdrawn_and_the_subscription_removed()
    {
        var folded = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Withdrawn(13, "one"), EventAt<EventStoreSubscriptionRemoved>(14)], _serializer);

        Assert.IsType<EventStoreSubscriptionLifecycle.NotLive>(folded);
    }

    EventStoreSubscriptionLifecycle.Live Fold(params AppendedEvent[] events) =>
        Assert.IsType<EventStoreSubscriptionLifecycle.Live>(EventStoreSubscriptionLifecycle.Fold(events, _serializer));
}
