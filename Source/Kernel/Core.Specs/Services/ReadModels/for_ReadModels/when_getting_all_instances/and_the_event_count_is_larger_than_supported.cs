// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_all_instances;

public class and_the_event_count_is_larger_than_supported : given.a_projection_replay
{
    Exception _error;

    void Establish() => _eventSequenceStorage.GetEventsWithLimit(EventSequenceNumber.First, Arg.Any<int>(), eventTypes: Arg.Any<IEnumerable<EventType>>())
        .Returns(Substitute.For<IEventCursor>());

    async Task Because() => _error = await Catch.Exception(() => _service.GetAllInstances(new()
    {
        EventStore = "test-store",
        Namespace = "test-namespace",
        ReadModelIdentifier = _readModelDefinition.Identifier,
        EventSequenceId = "event-log",
        EventCount = (ulong)int.MaxValue + 1
    }));

    [Fact] void should_refuse_the_request() => _error.ShouldBeOfExactType<ArgumentOutOfRangeException>();
    [Fact] void should_not_read_events() => _eventSequenceStorage.ReceivedCalls().ShouldBeEmpty();
}
