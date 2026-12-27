// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_the_reducer_answers_with_an_unknown_state_halfway : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _eventsPerBatch = 1;
        _failsAt = 2UL;
        _failingState = ObserverSubscriberState.None;
    }

    Task Because() => Perform();

    [Fact] void should_keep_the_stored_read_model() => StoredCount.ShouldEqual(WrongCount);

    [Fact]
    void should_record_one_failure_with_a_reason_at_the_start_of_the_range() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(),
        EventSequenceNumber.First,
        Arg.Is<IEnumerable<string>>(messages => messages.Any()),
        Arg.Any<string>(),
        Arg.Any<FailureKind>(),
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Any<PartitionFailureContext>());
}
