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
/// Continuing the earlier replay would skip the events before its checkpoint, and a deleted job stays listed while its steps
/// drain. A replay started before then would run beside it.
/// </summary>
public class and_an_earlier_replay_is_still_listed_as_running : given.an_unsubscribed_projection
{
    static readonly JobId _runningJob = JobId.New();
    int _startedWhileDraining;
    ObserverState _stateAfterItsReports = null!;

    void Establish()
    {
        ListTheEarlierReplay();
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(Task.CompletedTask);
    }

    void ListTheEarlierReplay() => HasOutstandingJobs(new JobState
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
        await _observer.RunWatchdogAsync();
        _startedWhileDraining = StartedReplays;
        await _observer.ReplayCancelled(null, _runningJob);
        await _observer.Replayed(42UL);
        _stateAfterItsReports = _stateStorage.State;
        HasOutstandingJobs();
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_not_stop_the_earlier_one_before_deleting() => await _jobsManager.DidNotReceive().Stop(_runningJob);
    [Fact] async Task should_delete_the_earlier_one() => await _jobsManager.Received(1).Delete(_runningJob);
    [Fact] void should_not_start_a_replay_beside_it() => _startedWhileDraining.ShouldEqual(0);
    [Fact] void should_keep_the_request_when_the_earlier_one_reports()
    {
        _stateAfterItsReports.IsReplaying.ShouldBeTrue();
        _stateAfterItsReports.ObserverWideClaim!.Job.ShouldEqual(JobId.NotSet);
    }

    [Fact] void should_start_a_new_replay_once_it_has_gone() => StartedReplays.ShouldEqual(1);
    [Fact] void should_not_take_the_earlier_one_as_the_requested_replay() => _stateStorage.State.ObserverWideClaim!.Job.ShouldNotEqual(_runningJob);
}
