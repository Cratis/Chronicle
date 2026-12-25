// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_the_key_store_cannot_answer : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _eventsPerBatch = 1;
        _keyStoreFailsAtCount = 2;
    }

    Task Because() => Perform();

    [Fact] void should_keep_the_stored_read_model() => StoredCount.ShouldEqual(WrongCount);

    [Fact]
    void should_hold_the_partition_from_the_start_of_the_range() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(),
        EventSequenceNumber.First,
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        FailureKind.ProtectedContentUnavailable,
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Is<PartitionFailureContext>(context => context.ReplayEpoch == _performState.ReplayEpoch));
}
