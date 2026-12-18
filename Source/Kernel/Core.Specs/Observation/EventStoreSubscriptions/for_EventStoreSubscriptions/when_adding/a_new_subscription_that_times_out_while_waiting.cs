// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class a_new_subscription_that_times_out_while_waiting : given.a_service_that_can_add
{
    Exception _error;

    void Establish() => _observer.IsSubscriptionEstablished().Returns(false);

    async Task Because() => _error = await Catch.Exception(() => _service.Add(Request()));

    [Fact] void should_append_subscription_added_event() =>
        _eventSequence.Received(1).Append(
            Arg.Is<EventSourceId>(id => id.Value == "test-subscription-id"),
            Arg.Any<EventStoreSubscriptionAdded>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());

    [Fact] void should_check_that_the_source_observer_is_established() =>
        _observer.Received(1).IsSubscriptionEstablished();

    [Fact] void should_not_fail_the_request() => _error.ShouldBeNull();
}