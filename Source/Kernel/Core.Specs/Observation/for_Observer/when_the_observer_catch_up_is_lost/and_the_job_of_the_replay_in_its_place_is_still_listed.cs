// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_job_of_the_replay_in_its_place_is_still_listed : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    [Theory]
    [InlineData(JobStatus.Running)]
    [InlineData(JobStatus.Stopped)]
    public async Task should_keep_the_partition_held(JobStatus status)
    {
        await LoseTheCatchUpAndRestart();
        GivenJobStatus(status);
        await _observer.RunWatchdogAsync();

        Stored.ReplayingPartitions.ShouldContain(_waitingPartition);
        Failed.ShouldBeEmpty();
    }
}
