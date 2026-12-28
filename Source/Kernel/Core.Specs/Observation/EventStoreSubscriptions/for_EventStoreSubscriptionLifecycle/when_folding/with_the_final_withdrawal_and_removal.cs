// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_the_final_withdrawal_and_removal : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Withdrawn(13, "one"), EventAt<EventStoreSubscriptionRemoved>(14)], _serializer);

    [Fact] void should_leave_the_subscription_inactive() => _lifecycle.ShouldBeOfExactType<EventStoreSubscriptionLifecycle.NotLive>();
}
