// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

public class and_nothing_arrived_since : given.an_observer_with_one_partition_being_caught_up
{
    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            PartitionClaims = [new(_partition, ClaimHolderKind.PartitionCatchUp, null, new(1), 43UL, [])],
            OwnershipRevision = new(1)
        };
        await Crash();
        EventSequenceDoesNotHaveNextEvent(_lastHandledEventSequenceNumber);
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, _lastHandledEventSequenceNumber);

    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] void should_release_the_claim() => _stateStorage.State.PartitionClaims.ShouldBeEmpty();
    [Fact] void should_not_change_the_last_handled_event() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(_lastHandledEventSequenceNumber);
    [Fact] void should_not_change_the_next_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_nextEventSequenceNumber);
    [Fact] void should_not_fail_the_partition() => _failedPartitionsStorage.State.HasFailedPartitions.ShouldBeFalse();
    [Fact] void should_not_start_another_catch_up() => CheckDidNotStartCatchupJob();
}
