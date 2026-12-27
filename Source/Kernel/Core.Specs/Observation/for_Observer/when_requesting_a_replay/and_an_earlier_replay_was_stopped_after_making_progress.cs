// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// The stopped job carries the claim the observer held. Resuming it would leave what it had already handled as it was.
/// </summary>
public class and_an_earlier_replay_was_stopped_after_making_progress : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            IsReplaying = true,
            NextEventSequenceNumber = 10UL,
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, _stoppedJob, new ClaimEpoch(1UL), 10UL, [])
        };
        await Crash();
        HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown]) { OwnershipEpoch = 1UL }
        });
    }

    async Task Because()
    {
        await _observer.RequestReplay();
        await Subscribe();
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_start_a_new_replay() => StartedReplays.ShouldEqual(1);
    [Fact] async Task should_not_resume_the_stopped_one() => await _jobsManager.DidNotReceive().Resume(_stoppedJob);
}
