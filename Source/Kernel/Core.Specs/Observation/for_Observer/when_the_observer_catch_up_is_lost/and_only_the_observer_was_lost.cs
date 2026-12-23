// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// Only the observer stopped. The catch-up job has no epoch, but the claim names it, so it still owns the partitions.
/// </summary>
public class and_only_the_observer_was_lost : given.an_existing_catch_up_that_started_before_the_cursor
{
    Task Establish() => CatchUpWithExistingJob(JobStatus.Running);

    Task Because() => RestartWhileTheCatchUpRuns();

    [Fact] void should_keep_the_partition_held() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_not_catch_up_the_partition_separately() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>().ShouldBeEmpty();
}
