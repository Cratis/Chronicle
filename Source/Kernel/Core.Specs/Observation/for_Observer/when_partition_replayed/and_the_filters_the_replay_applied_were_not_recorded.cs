// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_filters_the_replay_applied_were_not_recorded : given.a_failure_without_a_position
{
    void Establish() => _job.FiltersApplied = null;

    Task Because() => CompleteReplay();

    [Fact] void should_keep_the_failure() => PartitionIsFailed.ShouldBeTrue();
    [Fact] void should_release_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
