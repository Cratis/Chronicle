// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class is_only_removed_by_its_own_replay : a_partition_with_replay_requests
{
    [Fact]
    public async Task should_coalesce_a_second_request_but_not_a_different_bound()
    {
        await Reactivate();
        await ReturnToRouting();
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        await _observer.ReplayPartition(_partition);
        await _observer.ReplayPartition(_partition);
        await Complete(1);
        await _observer.ReplayPartitionTo(_partition, _heldBack);
        _stateStorage.State.PartitionRepairs!.Length.ShouldEqual(2);
        await Complete(2);
        await Complete(3);

        _starts.Select(_ => _.Request.ToSequenceNumber).ShouldEqual(new[] { EventSequenceNumber.First, EventSequenceNumber.Max, EventSequenceNumber.Max, _heldBack });
        _stateStorage.State.PartitionRepairs.ShouldBeNull();
    }

    [Fact]
    public async Task should_retain_the_request_on_old_unstamped_and_repeated_reports()
    {
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        await Reactivate();
        await ReturnToRouting();
        await Complete(0);
        await _observer.PartitionReplayed(_partition, EventSequenceNumber.First, EventSequenceNumber.First, [], null, _starts[1].Id);
        await _observer.PartitionReplayed(_partition, EventSequenceNumber.First, EventSequenceNumber.First, [], _starts[1].Request.OwnershipEpoch);
        _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);
        await Complete(1);
        await Complete(1);

        _starts.Count.ShouldEqual(2);
        _stateStorage.State.PartitionRepairs.ShouldBeNull();
    }
}
