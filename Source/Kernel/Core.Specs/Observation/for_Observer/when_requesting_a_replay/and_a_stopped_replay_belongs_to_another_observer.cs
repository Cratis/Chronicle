// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_a_stopped_replay_belongs_to_another_observer : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();
    ReplayRequestOutcome _outcome;

    void Establish() => HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey with { ObserverId = "another-observer" }, ObserverType.Projection, [EventType.Unknown])
        });

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_report_the_replay_as_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] async Task should_leave_the_job_alone() => await _jobsManager.DidNotReceive().Delete(Arg.Any<JobId>());
}
