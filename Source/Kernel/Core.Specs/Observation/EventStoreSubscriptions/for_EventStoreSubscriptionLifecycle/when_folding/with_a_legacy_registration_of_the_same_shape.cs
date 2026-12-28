// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_legacy_registration_of_the_same_shape : given.a_subscription_history
{
    static readonly EventType _legacy = new("legacy", 1);
    static readonly EventType _first = new("first", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    EventStoreSubscriptionLifecycle.Live Live => (EventStoreSubscriptionLifecycle.Live)_lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Added(13, new("source", [_legacy]))], _serializer);

    [Fact] void should_keep_the_contribution_alongside_the_legacy_types() => Live.Definition.EventTypes.ShouldContainOnly(_first, _legacy);
}
