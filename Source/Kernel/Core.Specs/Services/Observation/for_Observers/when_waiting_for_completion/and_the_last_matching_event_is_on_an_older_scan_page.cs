// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_completion;

public class and_the_last_matching_event_is_on_an_older_scan_page : given.an_observer_with_filtered_event
{
    WaitForObserverCompletionResponse _result;

    void Establish()
    {
        SetFilters(new Concepts.Observation.ObserverFilters(["priority"]));
        var older = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new EventType("a-recorded", 1), 85_000UL);
        _appendedEvent = older with { Context = older.Context with { Tags = [new Tag("priority")] } };

        // The newest page holds no matching event; the next page does.
        _cursor.MoveNext().Returns(false, true, false);
    }

    async Task Because() => _result = await _observers.WaitForCompletion(new WaitForObserverCompletionRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
        FirstEventSequenceNumber = 1UL,
        TailEventSequenceNumber = 100_001UL,
        EventTypeTails = [new AppendedEventTypeTail { EventType = new Contracts.Events.EventType { Id = "a-recorded", Generation = 1 }, SequenceNumber = 100_001UL }],
        TimeoutMilliseconds = 1
    });

    [Fact] void should_scan_the_next_older_page() => _eventSequence.Received().GetRange((EventSequenceNumber)80_002UL, (EventSequenceNumber)90_001UL, Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_scan_beyond_the_page_with_the_match() => _eventSequence.DidNotReceive().GetRange((EventSequenceNumber)70_002UL, (EventSequenceNumber)80_001UL, Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<CancellationToken>());
    [Fact] void should_wait_for_the_last_matching_event() => _result.OutstandingObservers.ShouldContain("filtered-observer");
}
