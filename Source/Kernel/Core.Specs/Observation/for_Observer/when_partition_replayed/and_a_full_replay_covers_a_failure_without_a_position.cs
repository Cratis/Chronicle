// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_full_replay_covers_a_failure_without_a_position : given.a_failure_without_a_position
{
    Task Because() => CompleteReplay();

    [Fact] void should_resolve_the_failure() => PartitionIsFailed.ShouldBeFalse();
    [Fact] void should_decrement_failed_partition_count() => _stateStorage.State.FailedPartitionCount.ShouldEqual(FailedPartitionCount.Zero);
}
