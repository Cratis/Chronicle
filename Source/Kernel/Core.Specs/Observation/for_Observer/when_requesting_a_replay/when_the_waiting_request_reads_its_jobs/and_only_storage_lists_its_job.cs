// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.when_the_waiting_request_reads_its_jobs;

public class and_only_storage_lists_its_job : given.a_waiting_request
{
    void Establish() => StorageSays(JobStatus.Running);

    Task Because() => Subscribe();

    [Fact] void should_not_start_a_replay() => StartedReplays.ShouldEqual(0);
    [Fact] void should_take_over_the_job() => _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(_job);
    [Fact] async Task should_not_delete_the_job() => await _jobsManager.DidNotReceive().Delete(_job);
}
