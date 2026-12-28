// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_replacement_contribution : given.a_subscription_history
{
    static readonly EventType _legacy = new("legacy", 1);
    static readonly EventType _first = new("first", 1);
    static readonly EventType _second = new("second", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    EventStoreSubscriptionLifecycle.Live Live => (EventStoreSubscriptionLifecycle.Live)_lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Contributed(13, "two", _second), Contributed(14, "one", _legacy)], _serializer);

    [Fact] void should_replace_only_the_owners_previous_types() => Live.Definition.EventTypes.ShouldContainOnly(_legacy, _second);
}
