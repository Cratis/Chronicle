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

        // Time stands still while the pages are scanned, so a slow runner cannot hit the deadline between pages.
        // The first wait between polls moves past the deadline, which ends the call.
        var timestamp = 0L;
        var clock = Substitute.For<TimeProvider>();
        clock.TimestampFrequency.Returns(TimeSpan.TicksPerSecond);
        clock.GetTimestamp().Returns(_ => Interlocked.Read(ref timestamp));
        clock.CreateTimer(Arg.Any<TimerCallback>(), Arg.Any<object?>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>()).Returns(call =>
        {
            Interlocked.Exchange(ref timestamp, TimeSpan.TicksPerMinute);
            var callback = call.Arg<TimerCallback>();
            var state = call[1];
            ThreadPool.QueueUserWorkItem(_ => callback(state));
            return Substitute.For<ITimer>();
        });
        ((Observers)_observers).CompletionTimeProvider = clock;
    }

    async Task Because() => _result = await _observers.WaitForCompletion(new WaitForObserverCompletionRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
        FirstEventSequenceNumber = 1UL,
        TailEventSequenceNumber = 100_001UL,
        EventTypeTails = [new AppendedEventTypeTail { EventType = new Contracts.Events.EventType { Id = "a-recorded", Generation = 1 }, SequenceNumber = 100_001UL }],
        TimeoutMilliseconds = 1_000
    });

    [Fact] void should_scan_the_next_older_page() => _eventSequence.Received().GetRange((EventSequenceNumber)80_002UL, (EventSequenceNumber)90_001UL, Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_scan_beyond_the_page_with_the_match() => _eventSequence.DidNotReceive().GetRange((EventSequenceNumber)70_002UL, (EventSequenceNumber)80_001UL, Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<CancellationToken>());
    [Fact] void should_wait_for_the_last_matching_event() => _result.OutstandingObservers.ShouldContain("filtered-observer");
}
