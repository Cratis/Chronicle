// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_withdrawal_leaving_an_empty_registration : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Added(10, new("source", [])), Contributed(12, "one", _first), Withdrawn(13, "one")], _serializer);

    [Fact] void should_keep_the_registration_live() => Assert.IsType<EventStoreSubscriptionLifecycle.Live>(_lifecycle);
    [Fact] void should_deliver_no_event_types() => Assert.IsType<EventStoreSubscriptionLifecycle.Live>(_lifecycle).Definition.EventTypes.ShouldBeEmpty();
}
