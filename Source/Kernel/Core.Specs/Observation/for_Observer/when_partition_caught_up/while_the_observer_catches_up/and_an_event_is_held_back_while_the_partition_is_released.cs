// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

/// <summary>
/// The event arrives after storage has answered that nothing waits for the partition, so that answer does not cover it.
/// </summary>
public class and_an_event_is_held_back_while_the_partition_is_released : given.a_partition_with_its_own_catch_up
{
    bool _arrived;

    async Task Establish()
    {
        await StartObserverCatchUp();
        await ReportThePartition();
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_waitingPartition)
            .Returns(call => AnswerWhileAnEventArrives(call.Arg<EventSequenceNumber>()));
    }

    async Task Because()
    {
        await ConcludeObserverCatchUp();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_have_let_the_event_arrive_meanwhile() => _arrived.ShouldBeTrue();
    [Fact] void should_keep_the_hold() => IsHeld.ShouldBeTrue();
    [Fact] void should_catch_up_the_partition_to_the_event() => PartitionCaughtUpFrom.ShouldContainOnly([_waitingEvent.Next()]);

    async Task<Result<EventSequenceNumber, GetSequenceNumberError>> AnswerWhileAnEventArrives(EventSequenceNumber from)
    {
        if (_arrived) return from <= _nextEvent ? _nextEvent : EventSequenceNumber.Unavailable;
        _arrived = true;
        await _observer.Handle(_waitingPartition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _nextEvent)]);
        return EventSequenceNumber.Unavailable;
    }
}
