// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// A job from an earlier release carries no epoch, so a newer claim does not make it obsolete.
/// </summary>
public class and_an_earlier_replay_without_an_epoch_was_stopped : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();

    void Establish() => HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
        });

    async Task Because()
    {
        await _observer.RequestReplay();
        await Subscribe();
    }

    [Fact] async Task should_delete_the_stopped_replay() => await _jobsManager.Received(1).Delete(_stoppedJob);
    [Fact] async Task should_not_resume_it() => await _jobsManager.DidNotReceive().Resume(_stoppedJob);
    [Fact] void should_start_a_new_replay() => StartedReplays.ShouldEqual(1);
}
