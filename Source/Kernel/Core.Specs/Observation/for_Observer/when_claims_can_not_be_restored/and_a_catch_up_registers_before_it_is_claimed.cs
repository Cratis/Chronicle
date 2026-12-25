// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_claims_can_not_be_restored;

/// <summary>
/// The job prepares its steps, and registers their partitions, before the start that would claim it has returned.
/// </summary>
public class and_a_catch_up_registers_before_it_is_claimed : given.an_observer_whose_claims_can_not_be_restored
{
    ulong? _stampedEpoch;
    JobId? _claimedJob;

    async Task Establish()
    {
        await _observer.TransitionTo<Routing>();

        // The held partition's own job disappears after routing saw it.
        HasOutstandingJobs();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(async call =>
        {
            _stampedEpoch = call.Arg<CatchUpObserverRequest>().OwnershipEpoch;
            await _observer.RegisterCatchingUpPartitions(_job, _stampedEpoch, [_registered]);
            _claimedJob = _stateStorage.State.ObserverWideClaim?.Job;
            return Result<JobId, StartJobError>.Success(_job);
        });
    }

    async Task Because()
    {
        await _observer.CatchUp();
        await _observer.CaughtUp(_job, 150UL, 150UL);
    }

    [Fact] void should_not_stamp_the_job() => _stampedEpoch.ShouldBeNull();
    [Fact] void should_claim_the_observer_for_the_registering_job() => _claimedJob.ShouldEqual(_job);
    [Fact] void should_release_what_the_job_registered() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_registered);
    [Fact] void should_keep_the_hold_whose_own_job_disappeared() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_held);
}
