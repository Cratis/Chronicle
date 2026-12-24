// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_the_wide_job_completes_after_a_partition_job_disappears : given.an_observer_with_a_stored_catch_up_hold
{
    static readonly Key _widePartition = "wide-registration";
    readonly JobId _wideJob = JobId.New();
    readonly JobId _partitionJob = JobId.New();

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, _wideJob, new(HeldEpoch), _seededPosition, [])
        };

        // Only the partition's claim survived. Complete the wide job before routing can see the loss.
        await RestoreStoredHold(_grantPosition, claimedJob: _partitionJob);
        await _observer.RegisterCatchingUpPartitions(_wideJob, HeldEpoch, [_widePartition]);
    }

    Task Because() => _observer.CaughtUp(_wideJob, 150UL, 150UL);

    [Fact] void should_release_the_wide_claim() => _stateStorage.State.ObserverWideClaim.ShouldBeNull();
    [Fact] void should_release_the_wide_registration() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_widePartition);
    [Fact] void should_keep_the_partition_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_keep_the_partition_claim() => _stateStorage.State.PartitionClaims!.Single(_ => _.Partition == _partition).Job.ShouldEqual(_partitionJob);
}
