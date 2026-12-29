// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_the_job_is_listed_after_a_failed_start : given.a_waiting_replay_that_fails_to_start
{
    readonly JobId _job = JobId.New();

    async Task Establish()
    {
        await _observer.RunWatchdogAsync();
        HasOutstandingJobs(new JobState
        {
            Id = _job,
            Status = JobStatus.Running,
            Progress = new() { TotalSteps = 2 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
            {
                OwnershipEpoch = _stateStorage.State.ObserverWideClaim!.Epoch.Value
            }
        });
    }

    Task Because() => _observer.RunWatchdogAsync();

    [Fact] void should_take_over_the_job_without_waiting_for_the_delay() => _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(_job);
    [Fact] void should_not_start_another_job() => StartsSinceSubscribing.ShouldEqual(1);
}
