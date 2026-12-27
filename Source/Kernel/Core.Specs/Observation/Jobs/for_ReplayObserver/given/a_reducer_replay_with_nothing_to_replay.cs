// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.given;

/// <summary>
/// The job has no steps, so nothing opens the replay on the silos before the job completes.
/// </summary>
public class a_reducer_replay_with_nothing_to_replay : a_replay_observer_job
{
    protected bool _isReplaying = true;

    protected override void ConfigureSilo()
    {
        var jobsStorage = Substitute.For<Cratis.Choreography.Storage.IJobsStorage>();
        jobsStorage.GetFor(Arg.Any<string>(), Arg.Any<string>()).Returns(new Cratis.Choreography.Storage.JobsStorage(_jobStorage, _jobStepStorage));
        _silo.AddService(jobsStorage);
    }

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reducer };
        _observer.GetFailedPartitionKeys().Returns([]);
        _observer.GetState().Returns(_ => ObserverState.Empty with
        {
            IsReplaying = _isReplaying,
            ObserverWideClaim = _isReplaying ? new(ClaimHolderKind.ObserverReplay, _jobId, new(1), EventSequenceNumber.First, []) : null
        });
        _observer.Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>()).Returns(_ =>
        {
            _isReplaying = false;
            return Task.CompletedTask;
        });

        // A silo only finds a replay to end when it was begun.
        _replayServiceClient.EndReplayFor(Arg.Any<ObserverDetails>())
            .Returns(Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext)));
        _jobStepStorage.RemoveAllForJob(Arg.Any<JobId>()).Returns(Task.FromResult(Cratis.Monads.Catch.Success()));
        _jobStorage.RemoveTerminal(Arg.Any<JobId>()).Returns(Task.FromResult(Catch<bool>.Success(true)));
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _job.PrepareSynchronouslyForTesting = true;
    }
}
