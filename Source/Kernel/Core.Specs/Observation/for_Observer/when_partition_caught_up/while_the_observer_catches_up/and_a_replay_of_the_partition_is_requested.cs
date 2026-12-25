// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

/// <summary>
/// A replay reads the whole partition, so it need not wait for an observer-wide catch-up that leaves the partition out.
/// </summary>
public class and_a_replay_of_the_partition_is_requested : given.a_partition_with_its_own_catch_up
{
    async Task Establish()
    {
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await StartObserverCatchUp();
        await _observer.ReplayPartition(_waitingPartition);
    }

    Task Because() => ReportThePartition();

    [Fact] void should_replay_the_partition() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments())
        .OfType<ReplayObserverPartitionRequest>().Select(_ => _.Key).ShouldContainOnly([_waitingPartition]);
}
