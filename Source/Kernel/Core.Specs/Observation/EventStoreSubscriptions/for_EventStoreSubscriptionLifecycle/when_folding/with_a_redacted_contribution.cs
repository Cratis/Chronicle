// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_redacted_contribution : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Redact(Contributed(13, "two", _first))], _serializer);

    [Fact] void should_block_the_subscription() => _lifecycle.ShouldBeOfExactType<EventStoreSubscriptionLifecycle.Blocked>();
}
