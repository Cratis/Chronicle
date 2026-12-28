// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_a_contribution_of_another_shape : given.a_subscription_history
{
    static readonly EventType _first = new("first", 1);
    EventStoreSubscriptionLifecycle _lifecycle;

    EventStoreSubscriptionLifecycle.Live Live => (EventStoreSubscriptionLifecycle.Live)_lifecycle;

    void Because() => _lifecycle = EventStoreSubscriptionLifecycle.Fold([Contributed(12, "one", _first), Contributed(13, new EventStoreSubscriptionContributed("two", null, "other", [new("other", 1)]))], _serializer);

    [Fact] void should_ignore_the_mismatched_contribution() => Live.Definition.EventTypes.ShouldContainOnly(_first);
}
