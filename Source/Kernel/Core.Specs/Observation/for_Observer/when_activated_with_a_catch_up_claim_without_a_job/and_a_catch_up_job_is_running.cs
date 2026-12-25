// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_activated_with_a_catch_up_claim_without_a_job;

public class and_a_catch_up_job_is_running : given.a_stored_catch_up_claim
{
    readonly JobId _runningJob = JobId.New();
    bool _accepted;

    async Task Establish()
    {
        StoreClaimFor(JobId.NotSet);
        HoldNoPartition();

        // A job started before jobs were given an epoch, so only its id can match a claim.
        HasOutstandingJobs(new JobState
        {
            Id = _runningJob,
            Status = JobStatus.Running,
            Request = new CatchUpObserverRequest(_observerKey, _definitionStorage.State.Type, _waitingEvent, [event_type])
        });
        _jobsManager.ClearReceivedCalls();
        await Crash();
    }

    async Task Because()
    {
        _accepted = await _observer.RegisterCatchingUpPartitions(_runningJob, null, [_waitingPartition]);
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
    }

    [Fact] void should_accept_the_partitions_of_the_running_job() => _accepted.ShouldBeTrue();
    [Fact] void should_hold_the_partition_for_the_running_job() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_waitingPartition);
    [Fact] void should_give_the_claim_to_the_running_job() => StoredClaim!.Job.ShouldEqual(_runningJob);
    [Fact] void should_not_start_another_catch_up() => CatchUpsStartedFrom.ShouldBeEmpty();
}
