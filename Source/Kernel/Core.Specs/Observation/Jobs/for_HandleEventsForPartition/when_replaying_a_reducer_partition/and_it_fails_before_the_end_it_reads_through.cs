// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_it_fails_before_the_end_it_reads_through : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
        _failsAt = 2UL;
        _performState.RebuildsReadModel = false;
        _performState.ReadsThrough = 2UL;
    }

    Task Because() => Perform();

    [Fact]
    void should_report_the_failure_without_a_limit_on_the_partition() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(),
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        Arg.Any<FailureKind>(),
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Is<PartitionFailureContext>(context => context.ReplayEpoch == _performState.ReplayEpoch && context.ReplayUpTo == null));
}
