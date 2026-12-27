// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// A job from an earlier release carries no epoch, so a newer claim alone does not make it obsolete.
/// </summary>
public class and_an_earlier_replay_without_an_epoch_was_stopped : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();
    static readonly JobId _stoppedJobOfAnotherObserver = JobId.New();
    ReplayRequestOutcome _outcome;

    void Establish()
    {
        HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
        },
        new JobState
        {
            Id = _stoppedJobOfAnotherObserver,
            Status = JobStatus.Stopped,
            Request = new ReplayObserverRequest(_observerKey with { ObserverId = "another-observer" }, ObserverType.Projection, [EventType.Unknown])
        });
        _jobsManager.Resume(_stoppedJob).Returns(true);
    }

    async Task Because()
    {
        _outcome = await _observer.RequestReplay();
        await Crash();
        await Subscribe();
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_report_the_replay_as_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] async Task should_not_resume_the_stopped_one() => await _jobsManager.DidNotReceive().Resume(_stoppedJob);
    [Fact] void should_start_a_new_replay() => StartedReplays.ShouldEqual(1);
    [Fact] async Task should_remove_the_stopped_one() => await _jobsManager.Received(1).Delete(_stoppedJob);
    [Fact] async Task should_leave_the_job_of_another_observer() => await _jobsManager.DidNotReceive().Delete(_stoppedJobOfAnotherObserver);
}
