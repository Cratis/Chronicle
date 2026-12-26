// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_a_stopped_replay_can_not_be_deleted : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();
    ReplayRequestOutcome _outcome;

    void Establish()
    {
        HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
        });
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(Task.CompletedTask);
    }

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_refuse_the_replay() => _outcome.ShouldEqual(ReplayRequestOutcome.Refused);
    [Fact] void should_not_store_a_waiting_replay() => _stateStorage.State.IsReplaying.ShouldBeFalse();
}
