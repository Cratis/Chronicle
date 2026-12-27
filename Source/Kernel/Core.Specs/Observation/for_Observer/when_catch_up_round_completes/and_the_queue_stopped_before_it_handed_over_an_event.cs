// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catch_up_round_completes;

/// <summary>
/// The step of B read to 9 and the step of A to 12. Event 10 of B was waiting in the live queue when its server stopped, so the
/// observer is neither given the event nor told that it was discarded.
/// </summary>
public class and_the_queue_stopped_before_it_handed_over_an_event : given.an_observer_with_skip_detection
{
    readonly AppendedEvent[] _log = [EventOf("B", 9UL), EventOf("B", 10UL), EventOf("A", 12UL)];

    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 9UL };
        await _observer.RegisterCatchingUpPartitions(["A", "B"]);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)12UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => Next(_log, call.ArgAt<EventSequenceNumber>(0)));
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(call => Next(_log.Where(_ => _.Context.EventSourceId == call.ArgAt<EventSourceId>(2)), call.ArgAt<EventSequenceNumber>(0)));
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IEventCursor>(new ListEventCursor(_log.Where(_ =>
                _.Context.SequenceNumber >= call.ArgAt<EventSequenceNumber>(0) && _.Context.SequenceNumber <= call.ArgAt<EventSequenceNumber>(1)))));
    }

    // CatchUpObserver reports the furthest position any step reached: A at 12, not B at 9.
    async Task Because() => await _observer.CaughtUp(JobId.NotSet, 12UL, 12UL);

    [Fact] void should_have_a_reader_for_the_waiting_event() =>
        (_stateStorage.State.NextEventSequenceNumber <= 10UL || PartitionCatchUps().Any(_ => _.Key == (Key)"B" && _.FromSequenceNumber <= 10UL)).ShouldBeTrue();

    static AppendedEvent EventOf(string partition, ulong sequenceNumber)
    {
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, sequenceNumber);
        return @event with { Context = @event.Context with { EventSourceId = partition } };
    }

    static Result<EventSequenceNumber, GetSequenceNumberError> Next(IEnumerable<AppendedEvent> events, EventSequenceNumber from) =>
        events.FirstOrDefault(_ => _.Context.SequenceNumber >= from) is { } next ? next.Context.SequenceNumber : GetSequenceNumberError.NotFound;

    IEnumerable<CatchUpObserverPartitionRequest> PartitionCatchUps() =>
        _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>();
}
