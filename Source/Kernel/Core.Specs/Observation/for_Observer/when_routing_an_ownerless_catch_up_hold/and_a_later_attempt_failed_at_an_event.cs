// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// A replay that fails adds an attempt of its own. The events the lost catch-up missed are still missing.
/// </summary>
public class and_a_later_attempt_failed_at_an_event : given.an_observer_with_a_stored_catch_up_hold
{
    PartitionRecoveryOutcome _retry;
    Exception _clearing;

    async Task Establish()
    {
        await RestoreStoredHold(null);
        await RouteAndSettle();
        await _observer.PartitionFailed(_partition, _grantPosition, ["The replay failed"], string.Empty);
    }

    async Task Because()
    {
        _retry = await _observer.TryStartRecoverJobForFailedPartition(_partition);
        _clearing = await Catch.Exception(() => _observer.ClearPartitionQuarantine(_partition, true));
        await _observer.FailedPartitionRecovered(_partition, 100UL);
    }

    [Fact] void should_refuse_the_retry() => _retry.ShouldEqual(PartitionRecoveryOutcome.PartitionQuarantined);
    [Fact] void should_refuse_to_clear_the_quarantine() => _clearing.ShouldNotBeNull();
    [Fact] void should_not_start_a_retry() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    [Fact] void should_keep_the_partition_failed() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
}
