// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_job_of_the_replay_in_its_place_is_deleted : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _jobs.Clear();
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_not_hold_the_partition() => Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
    [Fact] void should_fail_the_partition_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_rebuild_the_read_model_when_it_is_retried() => Failed.Single().ReplayEpoch.ShouldNotBeNull();
}
