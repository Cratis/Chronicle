// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// An operator can have resumed the earlier replay, or a lost server can have left it listed as running. Continuing it would
/// skip the events before its checkpoint.
/// </summary>
public class and_an_earlier_replay_is_still_listed_as_running : given.an_unsubscribed_projection
{
    static readonly JobId _runningJob = JobId.New();

    void Establish() => HasOutstandingJobs(new JobState
    {
        Id = _runningJob,
        Status = JobStatus.Running,
        Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
        Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
    });

    async Task Because()
    {
        await _observer.RequestReplay();
        await Subscribe();
    }

    [Fact] void should_start_a_new_replay() => StartedReplays.ShouldEqual(1);
    [Fact] void should_not_take_the_earlier_one_as_the_requested_replay() => _stateStorage.State.ObserverWideClaim!.Job.ShouldNotEqual(_runningJob);
}
