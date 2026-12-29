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
    [Fact] void should_say_that_the_partition_has_to_be_replayed() => _failedPartitionsStorage.State.Partitions.Single().LastAttempt.Messages.ShouldContainOnly(Observer.InterruptedReplayReason);
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_start_catch_up_at_the_advanced_shared_cursor() => CheckDidNotStartCatchupJob();
}
