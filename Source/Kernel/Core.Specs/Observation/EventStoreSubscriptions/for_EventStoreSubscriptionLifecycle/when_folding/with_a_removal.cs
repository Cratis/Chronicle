// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_removal : given.a_subscription_history
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_end_the_lifetime_even_if_the_removal_was_redacted(bool redacted)
    {
        var added = Added(12, new("source", [new("first", 1)]));
        var removed = EventAt<EventStoreSubscriptionRemoved>(16);

        var notLive = Assert.IsType<EventStoreSubscriptionLifecycle.NotLive>(EventStoreSubscriptionLifecycle.Fold([added, redacted ? Redact(removed) : removed], _serializer));

        notLive.HistoricSources.ShouldContainOnly((EventStoreName)"source");
    }

    [Fact]
    public void should_end_a_blocked_lifetime()
    {
        var erased = Redact(EventAt<EventStoreSubscriptionAdded>(12));
        var removed = EventAt<EventStoreSubscriptionRemoved>(16);

        Assert.IsType<EventStoreSubscriptionLifecycle.NotLive>(EventStoreSubscriptionLifecycle.Fold([erased, removed], _serializer));
    }

    [Fact]
    void should_start_a_fresh_lifetime_on_re_registration()
    {
        var first = Added(12, new("source", [new("first", 1)]));
        var removed = EventAt<EventStoreSubscriptionRemoved>(16);
        var latest = Added(18, new("source", [new("latest", 1)]));

        var live = Assert.IsType<EventStoreSubscriptionLifecycle.Live>(EventStoreSubscriptionLifecycle.Fold([first, removed, latest], _serializer));

        live.Definition.EventTypes.ShouldContainOnly(new EventType("latest", 1));
        live.LifetimeStart.ShouldEqual((EventSequenceNumber)18);
    }
}
