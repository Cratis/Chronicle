// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

/// <summary>
/// How far the partition got is lost with the activation, and no stored job tells where it started.
/// </summary>
public class and_the_observer_stops_before_the_partition_is_released : given.a_partition_with_its_own_catch_up
{
    async Task Establish()
    {
        await StartObserverCatchUp();
        await ReportThePartition();
        _jobStorage.GetJob(_observerCatchUp).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));
    }

    async Task Because()
    {
        await RestartAndRoute();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_record_the_partition_as_failed() => _failedPartitionsStorage.State.Partitions.Select(_ => _.Partition).ShouldContainOnly([_waitingPartition]);
}
