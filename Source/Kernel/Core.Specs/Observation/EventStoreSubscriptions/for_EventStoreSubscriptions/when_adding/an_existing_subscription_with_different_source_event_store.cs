// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_existing_subscription_with_different_source_event_store : given.a_service_that_can_add
{
    void Establish()
    {
        _eventStores.Add("new-source-event-store");
        _committed.Commit(new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition("test-subscription-id", "old-source-event-store", [new EventType("InvitationAccepted", 1)]));
    }

    async Task Because() => await _service.Add(Request("new-source-event-store", new Contracts.Events.EventType { Id = "InvitationAccepted", Generation = 1 }));

    [Fact] void should_append_subscription_added_event_for_updated_source_event_store() =>
        _eventSequence.Received(1).Append(
            Arg.Is<EventSourceId>(id => id.Value == "test-subscription-id"),
            Arg.Is<EventStoreSubscriptionAdded>(added => added.SourceEventStore.Value == "new-source-event-store"),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());

    [Fact] void should_check_that_the_source_observer_is_established() =>
        _observer.Received(1).IsSubscriptionEstablished();
}
