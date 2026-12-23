// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_restarting_a_reactor_after_losing_a_partition_replay_start_answer : given.an_observer_that_lost_a_partition_replay_start_answer
{
    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        await _definitionStorage.WriteStateAsync();
    }

    Task Because() => LoseStartAnswerAndRestart();

    [Fact] void should_hold_the_partition_before_restart() => _heldBeforeRestart.ShouldBeTrue();
    [Fact] void should_keep_the_partition_replaying_without_a_safe_restart_position() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_fail_the_partition() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_not_start_catch_up_at_the_advanced_shared_cursor() => CheckDidNotStartCatchupJob();
}
