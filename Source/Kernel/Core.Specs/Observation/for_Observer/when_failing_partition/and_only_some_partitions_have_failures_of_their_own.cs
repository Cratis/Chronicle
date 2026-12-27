// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_only_some_partitions_have_failures_of_their_own : given.an_observer_with_subscription
{
    ObserverRunningState _beforeSecondOwnFailure;

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, QuarantineOnFailedPartitionCount = 2 };

    async Task Because()
    {
        await _observer.PartitionFailed("first", 10UL, ["failed"], string.Empty, FailureKind.Handling);
        var refusal = new PartitionFailureContext { IsRefusalOnly = true };
        await _observer.PartitionFailed("first", 11UL, ["refused"], string.Empty, FailureKind.Handling, null, null, refusal);
        await _observer.PartitionFailed("second", 11UL, ["refused"], string.Empty, FailureKind.Handling, null, null, refusal);
        _beforeSecondOwnFailure = _stateStorage.State.RunningState;
        await _observer.PartitionFailed("second", 11UL, ["failed"], string.Empty, FailureKind.Handling);
    }

    [Fact] void should_not_count_the_partition_with_only_refusals() => _beforeSecondOwnFailure.ShouldNotEqual(ObserverRunningState.Quarantined);
    [Fact] void should_quarantine_once_two_partitions_have_failed() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Quarantined);
}
