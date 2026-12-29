// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

/// <summary>
/// The step ends where the replay ends, but the retry that follows must read every event of the partition to rebuild its read model.
/// </summary>
public class and_a_replay_of_the_whole_observer_fails : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _failsAt = 1UL;
        _performState.RebuildsReadModel = false;
        _performState.EndEventSequenceNumber = 2UL;
    }

    Task Because() => Perform();

    [Fact] void should_report_the_failure_without_an_end() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(),
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        Arg.Any<FailureKind>(),
        Arg.Any<FailedPartitionId?>(),
        Arg.Any<Guid?>(),
        Arg.Is<PartitionFailureContext>(context => context.ReplayEpoch == _performState.ReplayEpoch && context.ReplayUpTo == null));
}
