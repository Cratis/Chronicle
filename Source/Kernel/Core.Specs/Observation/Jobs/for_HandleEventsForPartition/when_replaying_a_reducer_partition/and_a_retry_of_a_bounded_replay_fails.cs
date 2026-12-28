// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

/// <summary>
/// The retry of a bounded replay is delivered as a replay. Its failure must keep the bound, so the next retry still stops there.
/// </summary>
public class and_a_retry_of_a_bounded_replay_fails : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _failsAt = 1UL;
        _performState.RebuildsReadModel = false;
        _performState.RetriesFailedPartition = true;
        _performState.EndEventSequenceNumber = 2UL;
    }

    Task Because() => Perform();

    [Fact] void should_report_the_failure_with_the_bound() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(),
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        Arg.Any<FailureKind>(),
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Is<PartitionFailureContext>(context => context.ReplayEpoch == _performState.ReplayEpoch && context.ReplayUpTo == (EventSequenceNumber)2UL));
}
