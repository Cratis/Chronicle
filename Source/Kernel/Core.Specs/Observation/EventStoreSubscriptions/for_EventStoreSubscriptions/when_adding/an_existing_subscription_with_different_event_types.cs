// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_existing_subscription_with_different_event_types : given.a_service_that_can_add
{
    void Establish() => _committed.Commit(new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition("test-subscription-id", Source, [new EventType("existing-event-type", 1)]));

    async Task Because() => await _service.Add(Request(Source, new Contracts.Events.EventType { Id = "new-event-type", Generation = 1 }));

    [Fact] void should_append_subscription_added_event_for_updated_definition() =>
        _eventSequence.Received(1).Append(
            Arg.Is<EventSourceId>(id => id.Value == "test-subscription-id"),
            Arg.Is<EventStoreSubscriptionAdded>(added => added.EventTypes.Any(type => type.Id.Value == "new-event-type")),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());

    [Fact] async Task should_publish_the_updated_event_types() =>
        (await _committed.Store.Get("test-subscription-id"))!.EventTypes.Select(type => type.Id.Value).ShouldContainOnly("existing-event-type", "new-event-type");

    [Fact] void should_check_that_the_source_observer_is_established() =>
        _observer.Received(1).IsSubscriptionEstablished();
}
