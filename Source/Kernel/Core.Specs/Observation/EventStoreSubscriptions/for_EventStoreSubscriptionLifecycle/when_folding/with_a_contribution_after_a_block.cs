// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_contribution_after_a_block : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    EventStoreSubscriptionLifecycle.Live Live => (EventStoreSubscriptionLifecycle.Live)_lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Redact(EventAt<EventStoreSubscriptionAdded>(12)), Contributed(13, "one", _first)], _serializer);

    [Fact] void should_start_a_new_lifetime() => Live.LifetimeStart.ShouldEqual((EventSequenceNumber)13);
}
