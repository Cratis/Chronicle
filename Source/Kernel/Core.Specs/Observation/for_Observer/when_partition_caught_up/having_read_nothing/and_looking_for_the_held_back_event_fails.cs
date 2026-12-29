// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

public class and_looking_for_the_held_back_event_fails : for_Observer.given.an_observer_with_skip_detection
{
    static readonly Key _partition = "Q";

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 9UL };
        await _observer.RegisterCatchingUpPartitions([_partition]);
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _eventSequence
            .GetNextSequenceNumberGreaterOrEqualTo(10UL, Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(Result<EventSequenceNumber, GetSequenceNumberError>.Failed(GetSequenceNumberError.StorageError));
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, 9UL);

    [Fact] void should_keep_the_event_held_back() => _stateStorage.State.HeldBackDeliveries!.Single().First.ShouldEqual<EventSequenceNumber>(10UL);
    [Fact] void should_fail_the_partition() => _failedPartitionsState.Partitions.Single().Partition.ShouldEqual(_partition);
}
