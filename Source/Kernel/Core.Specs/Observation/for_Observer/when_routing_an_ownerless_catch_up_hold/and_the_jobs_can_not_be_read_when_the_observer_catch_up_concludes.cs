// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// The concluded catch-up handled the partitions it registered, so failing to look up the jobs must not leave them
/// behind as lost catch-ups.
/// </summary>
public class and_the_jobs_can_not_be_read_when_the_observer_catch_up_concludes : given.an_observer_with_a_stored_catch_up_hold
{
    static readonly JobId _observerCatchUp = JobId.New();
    bool _wasHeld;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, _observerCatchUp, new(HeldEpoch), _jobPosition, [])
        };
        HasOutstandingJobs(new JobState
        {
            Id = _observerCatchUp,
            Status = JobStatus.Running,
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, _jobPosition, [event_type]) { OwnershipEpoch = HeldEpoch }
        });
        await RestoreStoredHold(null);
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(
            Catch<IImmutableList<JobState>>.Failed(new JobStorageUnavailable()),
            Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty));
    }

    async Task Because()
    {
        _wasHeld = _stateStorage.State.CatchingUpPartitions.Contains(_partition);
        await _observer.CaughtUp(_observerCatchUp, 150UL);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_have_held_the_partition_until_then() => _wasHeld.ShouldBeTrue();
    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_record_a_failure() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeFalse();

    class JobStorageUnavailable() : Exception("The job storage is unavailable");
}
