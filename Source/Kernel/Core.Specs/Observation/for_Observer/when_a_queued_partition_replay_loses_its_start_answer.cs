// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A submitted follow-up is not eligible for the preparation retry even when its job is not listed yet.
/// </summary>
public class when_a_queued_partition_replay_loses_its_start_answer : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    /// <summary>
    /// The follow-up request submitted before the start answer got lost.
    /// </summary>
    ReplayObserverPartitionRequest _followUp;

    /// <summary>
    /// Queues a follow-up behind a successfully started replay, then loses the follow-up's start answer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task Establish()
    {
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        await _observer.ReplayPartition(_partition);
        await _observer.ReplayPartition(_partition);
        _jobsManager.ClearReceivedCalls();
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call =>
            {
                _followUp = call.Arg<ReplayObserverPartitionRequest>();
                return Task.FromException<Result<JobId, StartJobError>>(new TimeoutException());
            });
    }

    /// <summary>
    /// Lets the watchdog see the hold both before and after the job appears in storage.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task Because()
    {
        await Cratis.Specifications.Catch.Exception(() => _observer.PartitionReplayed(_partition, 44UL));
        await _observer.RunWatchdogAsync();

        HasOutstandingJobs(new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = _followUp });
        await _observer.RunWatchdogAsync();
    }

    /// <summary>
    /// The observer waits for the original submission and does not give its live events to a second job.
    /// </summary>
    [Fact]
    void should_keep_the_hold_without_submitting_another_replay()
    {
        _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
        _jobsManager.Received(1).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>());
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
    }
}
