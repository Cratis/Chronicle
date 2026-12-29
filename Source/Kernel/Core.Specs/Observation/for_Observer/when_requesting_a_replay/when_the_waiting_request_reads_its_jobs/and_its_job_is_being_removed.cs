// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.when_the_waiting_request_reads_its_jobs;

public class and_its_job_is_being_removed : given.a_waiting_request
{
    int _startedDuringRemoval;
    JobId _jobDuringRemoval = null!;

    void Establish() => StorageSays(JobStatus.Removing);

    async Task Because()
    {
        await Subscribe();
        await _observer.RunWatchdogAsync();
        _startedDuringRemoval = StartedReplays;
        _jobDuringRemoval = _stateStorage.State.ObserverWideClaim!.Job;

        StorageSays(null);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_not_start_a_replay_during_the_removal() => _startedDuringRemoval.ShouldEqual(0);
    [Fact] void should_not_take_over_the_job() => _jobDuringRemoval.ShouldEqual(JobId.NotSet);
    [Fact] void should_start_the_replay_once_the_job_has_gone() => StartedReplays.ShouldEqual(1);
}
