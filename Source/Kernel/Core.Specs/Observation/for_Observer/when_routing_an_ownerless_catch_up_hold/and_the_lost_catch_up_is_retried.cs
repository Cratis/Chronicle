// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// A retry has no position to start from. It would read nothing, clear the failure and leave the events missing.
/// </summary>
public class and_the_lost_catch_up_is_retried : given.an_observer_with_a_stored_catch_up_hold
{
    PartitionRecoveryOutcome _retry;
    Exception _clearingAndRetrying;
    Exception _clearing;

    async Task Establish()
    {
        await RestoreStoredHold(null);
        await RouteAndSettle();
    }

    async Task Because()
    {
        _retry = await _observer.TryStartRecoverJobForFailedPartition(_partition);
        _clearingAndRetrying = await Catch.Exception(() => _observer.ClearPartitionQuarantine(_partition, true));
        _clearing = await Catch.Exception(() => _observer.ClearPartitionQuarantine(_partition, false));
        await _observer.FailedPartitionRecovered(_partition, 100UL);
    }

    [Fact] void should_refuse_the_retry() => _retry.ShouldEqual(PartitionRecoveryOutcome.PartitionQuarantined);
    [Fact] void should_refuse_to_clear_the_quarantine_and_retry() => _clearingAndRetrying.ShouldNotBeNull();
    [Fact] void should_refuse_to_clear_the_quarantine() => _clearing.ShouldNotBeNull();
    [Fact] void should_not_start_a_retry() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    [Fact] void should_keep_the_partition_quarantined() => _failedPartitionsStorage.State.Partitions.Single().IsQuarantined.ShouldBeTrue();
}
