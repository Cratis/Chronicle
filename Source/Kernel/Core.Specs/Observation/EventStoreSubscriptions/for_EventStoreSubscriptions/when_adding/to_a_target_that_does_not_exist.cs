// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class to_a_target_that_does_not_exist : given.a_service_that_can_add
{
    async Task Because() => await _service.Add(Request());

    [Fact] void should_register_the_event_types_before_appending() =>
        Received.InOrder(() =>
        {
            _eventTypes.DiscoverAndRegister(Target);
            _eventSequence.Append(
                Arg.Any<EventSourceId>(),
                Arg.Any<object>(),
                Arg.Any<CorrelationId>(),
                Arg.Any<IEnumerable<Causation>>(),
                Arg.Any<Identity>(),
                Arg.Any<IEnumerable<Tag>>(),
                Arg.Any<EventSourceType>(),
                Arg.Any<EventStreamType>(),
                Arg.Any<EventStreamId>());
        });
}
