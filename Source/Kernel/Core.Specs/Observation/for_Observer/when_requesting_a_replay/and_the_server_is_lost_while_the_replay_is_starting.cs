// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// The claim of the new job is written before the job exists. A server lost in between must not bring the stopped job back.
/// </summary>
public class and_the_server_is_lost_while_the_replay_is_starting : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();
    static readonly JobId _newJob = JobId.New();

    void Establish()
    {
        HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
        });
        _jobsManager.Resume(_stoppedJob).Returns(true);
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(
                Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)),
                Task.FromResult(Result<JobId, StartJobError>.Success(_newJob)));
    }

    async Task Because()
    {
        await _observer.RequestReplay();
        await Subscribe();
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();
        await Crash();
        await Subscribe();
    }

    [Fact] async Task should_not_resume_the_stopped_one() => await _jobsManager.DidNotReceive().Resume(_stoppedJob);
    [Fact] void should_start_the_replay_again() => StartedReplays.ShouldEqual(2);
    [Fact] void should_store_the_job_that_runs_it() => _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(_newJob);
}
