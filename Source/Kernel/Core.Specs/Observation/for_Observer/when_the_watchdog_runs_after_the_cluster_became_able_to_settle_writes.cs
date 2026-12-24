// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_watchdog_runs_after_the_cluster_became_able_to_settle_writes : given.an_observer_with_an_ownerless_partition_replay
{
    bool _heldBelowTheFloor;
    bool _askedToSettleBelowTheFloor;
    int _failureWritesBelowTheFloor;

    protected override bool SettleFloorIsReached => false;

    async Task Because()
    {
        await RouteAndRepair();
        _failedPartitionsStorageStats.ResetCounts();
        await _observer.RunWatchdogAsync();
        await _observer.RunWatchdogAsync();
        _heldBelowTheFloor = _stateStorage.State.ReplayingPartitions.Contains(_partition) && !Failed.Any();
        _askedToSettleBelowTheFloor = _observerServiceClient.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(IObserverServiceClient.SettleWritesFor));
        _failureWritesBelowTheFloor = _failedPartitionsStorageStats.Writes;

        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_keep_the_hold_below_the_floor() => _heldBelowTheFloor.ShouldBeTrue();
    [Fact] void should_not_ask_the_silos_to_settle_writes_below_the_floor() => _askedToSettleBelowTheFloor.ShouldBeFalse();
    [Fact] void should_not_write_failures_below_the_floor() => _failureWritesBelowTheFloor.ShouldEqual(0);
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_retry_after_the_read_model_position() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
}
