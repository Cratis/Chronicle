// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// The observer-wide job starts from the shared cursor, which can be past the events the partition's own catch-up still
/// had to handle. Having the partition in its scope does not prove that nothing is missing.
/// </summary>
public class and_the_wide_job_also_registered_the_partition : given.an_observer_with_a_stored_catch_up_hold
{
    static readonly Key _widePartition = "wide-registration";
    readonly JobId _wideJob = JobId.New();

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, _wideJob, new(HeldEpoch), _seededPosition, [])
        };
        await RestoreStoredHold(_grantPosition, claimedJob: JobId.New());
        await _observer.RegisterCatchingUpPartitions(_wideJob, HeldEpoch, [_partition, _widePartition]);
    }

    Task Because() => _observer.CaughtUp(_wideJob, 150UL, 150UL);

    [Fact] void should_keep_the_hold_of_the_partition() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_release_the_other_registration() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_widePartition);
}
