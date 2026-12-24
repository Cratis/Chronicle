// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_state_writes_are_suspended_by_a_live_delivery;

public class and_the_start_of_a_partition_catch_up_is_refused : given.a_live_delivery_that_has_not_finished
{
    void Establish() => _jobsManager
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
        .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)));

    Task Because() => WhileDelivering(() => _observer.Handle(Partition, _events));

    [Fact] void should_try_the_partition_catch_up_once_without_an_epoch() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == Partition && _.OwnershipEpoch == null));
    [Fact] void should_not_leave_the_partition_catching_up() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(Partition);
    [Fact] void should_not_leave_a_claim_for_the_partition() => (_stateStorage.State.PartitionClaims ?? []).Any(_ => _.Partition == Partition).ShouldBeFalse();
}
