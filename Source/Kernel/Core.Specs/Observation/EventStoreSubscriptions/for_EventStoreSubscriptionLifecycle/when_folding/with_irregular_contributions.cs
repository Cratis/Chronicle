// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

[PerFactSpecificationLifecycle]
public class with_irregular_contributions : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);

    [Fact]
    void should_block_on_a_redacted_contribution()
    {
        var folded = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Redact(Contributed(13, "two", _first))], _serializer);

        Assert.IsType<EventStoreSubscriptionLifecycle.Blocked>(folded);
    }

    [Fact]
    void should_start_a_new_lifetime_with_a_contribution_after_a_block()
    {
        var folded = EventStoreSubscriptionLifecycle.Fold([Redact(EventAt<EventStoreSubscriptionAdded>(12)), Contributed(13, "one", _first)], _serializer);

        var live = Assert.IsType<EventStoreSubscriptionLifecycle.Live>(folded);
        live.LifetimeStart.ShouldEqual((EventSequenceNumber)13);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_not_publish_a_wildcard_from_contribution_history(bool withdrawn)
    {
        var events = withdrawn ? new[] { Contributed(12, "one", _first), Withdrawn(13, "one") } : [Contributed(12, "one")];

        (EventStoreSubscriptionLifecycle.Fold(events, _serializer) is EventStoreSubscriptionLifecycle.Live).ShouldBeFalse();
    }

    [Fact]
    void should_ignore_a_contribution_of_another_shape()
    {
        var mismatch = Contributed(13, new EventStoreSubscriptionContributed("two", null, "other", [new EventType("other", 1)]));

        var live = Assert.IsType<EventStoreSubscriptionLifecycle.Live>(EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), mismatch], _serializer));

        live.Definition.EventTypes.ShouldContainOnly(_first);
    }
}
