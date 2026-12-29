// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using FailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Observation.for_Observer.when_claims_can_not_be_restored;

/// <summary>
/// One hold still has its claim. The claim of the other one is the claim that can not be read.
/// </summary>
[PerFactSpecificationLifecycle]
public class and_partitions_are_held_for_replays_without_a_job : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly Key _unclaimed = "B";
    static readonly EventSequenceNumber _nextAfterJob = 31UL;
    readonly JobId _job = JobId.New();

    protected override ObserverType TypeOfObserver => ObserverType.Projection;

    protected override IEnumerable<JobState> StoredJobs
    {
        get
        {
            var job = DispatchedReplayJob(_job);
            job.Request = ReplayRequest() with { ReplaysAllEventTypes = true, OwnershipEpoch = 7UL };
            return [job];
        }
    }

    protected override void BeforeActivation()
    {
        GivenRecordedState(_job, 30UL);
        _stateStorage.State = _stateStorage.State with
        {
            ReplayingPartitions = new HashSet<Key> { _partition, _unclaimed },
            PartitionClaims =
            [
                new(_partition, ClaimHolderKind.PartitionReplay, null, new(7UL), _heldBack, []),
                new(null!, ClaimHolderKind.PartitionReplay, null, new(8UL), _heldBack, [])
            ],
            OwnershipRevision = new(8UL)
        };
    }

    Task Because() => RouteAndRepair();

    [Fact] void should_fail_the_claimed_partition_after_what_its_own_job_handled() => FailureOf(_partition).LastAttempt.SequenceNumber.ShouldEqual(_nextAfterJob);
    [Fact] void should_say_that_the_partition_whose_claim_was_lost_has_to_be_replayed() => FailureOf(_unclaimed).LastAttempt.Messages.ShouldContainOnly(Observer.InterruptedReplayReason);

    FailedPartition FailureOf(Key partition) => Failed.Single(_ => _.Partition == partition);
}
