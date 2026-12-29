// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_selected_type_replay_can_not_cover_a_failure_without_a_position : given.a_failure_without_a_position
{
    void Establish() => _job.Request = Request with { ReplaysAllEventTypes = false };

    Task Because() => CompleteReplay();

    [Fact] void should_keep_the_partition_failed() => PartitionIsFailed.ShouldBeTrue();
    [Fact] void should_stop_marking_the_partition_as_replaying() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
