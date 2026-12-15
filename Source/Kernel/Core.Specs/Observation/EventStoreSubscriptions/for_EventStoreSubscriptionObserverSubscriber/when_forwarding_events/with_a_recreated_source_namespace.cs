// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_recreated_source_namespace : given.a_subscriber_with_events
{
    IdempotencyKey[] _keys = null!;

    async Task Because()
    {
        await Forward();

        // The recreated history starts again at the same sequence numbers with events of its own.
        _events = [CreateEvent(42UL, "event-type-1"), CreateEvent(43UL, "event-type-2"), CreateEvent(44UL, "event-type-3")];
        await Forward();
        _keys = ForwardingKeys().ToArray();
    }

    [Fact] void should_use_distinct_keys_for_the_same_sequence_numbers_in_the_new_history() => _keys.Distinct().Count().ShouldEqual(_events.Length * 2);
}
