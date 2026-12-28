// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class without_a_stored_claim : given.an_observer_with_a_stored_catch_up_hold
{
    Task Establish() => RestoreStoredHold(null);

    Task Because() => RouteAndSettle();

    [Fact] void should_not_start_a_catch_up_from_a_guessed_position() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition));
    [Fact] void should_record_the_partition_as_failed() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
    [Fact] void should_record_that_the_missed_event_is_unknown() =>
        _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == _partition).LastAttempt.SequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_not_retry_the_partition_automatically() =>
        _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == _partition).IsQuarantined.ShouldBeTrue();
    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_partition);
}
