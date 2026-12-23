// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_an_empty_contribution : given.a_subscription_history
{
    EventStoreSubscriptionLifecycle _lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one")], _serializer);

    [Fact] void should_block_the_invalid_contribution() => Assert.IsType<EventStoreSubscriptionLifecycle.Blocked>(_lifecycle);
}
