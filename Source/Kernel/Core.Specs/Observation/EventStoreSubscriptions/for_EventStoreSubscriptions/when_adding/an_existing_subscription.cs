// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using EventStoreName = Cratis.Chronicle.Concepts.EventStoreName;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_existing_subscription : given.a_service_that_can_add
{
    async Task Establish()
    {
        var definition = new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition("test-subscription-id", Source, []);
        _committed.Commit(definition);
        await Publish(definition);
    }

    async Task Because() => await _service.Add(Request());

    [Fact] void should_not_append_subscription_added_event() =>
        _eventSequence.DidNotReceive().Append(
            Arg.Any<EventSourceId>(),
            Arg.Any<object>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());

    [Fact] void should_trigger_subscription_reactivation_for_the_source_event_store() =>
        _subscriptionsManager.Received(1).SourceEventStoreAdded(Arg.Is<EventStoreName>(name => name.Value == "source-event-store"));

    [Fact] void should_check_that_the_source_observer_is_established() =>
        _observer.Received(1).IsSubscriptionEstablished();
}
