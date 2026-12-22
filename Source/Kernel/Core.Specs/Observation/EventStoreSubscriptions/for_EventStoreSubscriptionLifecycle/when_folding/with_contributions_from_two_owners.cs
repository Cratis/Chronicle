// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_contributions_from_two_owners : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);
    static readonly EventType _second = new("second", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    EventStoreSubscriptionLifecycle.Live Live => (EventStoreSubscriptionLifecycle.Live)_lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Contributed(13, "two", _second)], _serializer);

    [Fact] void should_deliver_the_union() => Live.Definition.EventTypes.ShouldContainOnly(_first, _second);
    [Fact] void should_keep_the_lifetime_started_by_the_first_contribution() => Live.LifetimeStart.ShouldEqual((EventSequenceNumber)12);
}
