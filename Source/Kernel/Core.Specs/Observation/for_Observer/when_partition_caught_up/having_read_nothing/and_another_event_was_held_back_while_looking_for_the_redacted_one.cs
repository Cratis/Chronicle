// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

/// <summary>
/// The lookup says nothing about an event that arrives while it is awaited, so that event stays held back.
/// </summary>
public class and_another_event_was_held_back_while_looking_for_the_redacted_one : for_Observer.given.an_observer_with_skip_detection
{
    static readonly Key _partition = "Q";

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 9UL };
        await _observer.RegisterCatchingUpPartitions([_partition]);
        await HoldBack(10UL);
        _eventSequence
            .GetNextSequenceNumberGreaterOrEqualTo(10UL, Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(async _ =>
            {
                await _observer.RegisterCatchingUpPartitions([_partition]);
                await HoldBack(12UL);
                return Result<EventSequenceNumber, GetSequenceNumberError>.Failed(GetSequenceNumberError.NotFound);
            });
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, 9UL);

    [Fact] void should_stop_holding_back_the_redacted_event() => _stateStorage.State.HeldBackDeliveries!.Single().First.ShouldBeGreaterThan((EventSequenceNumber)10UL);
    [Fact] void should_keep_the_event_that_arrived_held_back() => _stateStorage.State.HeldBackDeliveries!.Single().Last.ShouldEqual<EventSequenceNumber>(12UL);

    Task HoldBack(EventSequenceNumber sequenceNumber) =>
        _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, sequenceNumber)]);
}
