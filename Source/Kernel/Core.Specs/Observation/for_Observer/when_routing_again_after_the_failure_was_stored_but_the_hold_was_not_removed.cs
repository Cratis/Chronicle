// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_again_after_the_failure_was_stored_but_the_hold_was_not_removed : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    void Establish() => GivenRecordedState(_jobId, 47UL);

    async Task Because()
    {
        var held = _stateStorage.State;
        var (claims, revision) = (held.PartitionClaims, held.OwnershipRevision);
        await RouteAndRepair();

        // As the records stand when the silo stops between the two writes: the hold and its claim are removed together.
        _stateStorage.State = _stateStorage.State with
        {
            ReplayingPartitions = new HashSet<Key> { _partition },
            PartitionClaims = claims,
            OwnershipRevision = revision
        };
        await Crash();
        _observer.SetSubscription(subscription);
        await RouteAndRepair();
    }

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_record_the_failure_twice() => Failed.Single().Attempts.Count().ShouldEqual(1);
}
