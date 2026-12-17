// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_fails_while_holding_a_claim;

public class and_it_held_a_catch_up_claim : for_Observer.given.an_observer_with_metrics
{
    protected override Configuration.Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0 };

    int _divergencesBeforeFailure;

    int _claimsBeforeFailure;

    async Task Establish()
    {
        await _observer.GrantPartitionsBeforeStart(["partition"], ClaimHolderKind.PartitionCatchUp, 42UL);
        _claimsBeforeFailure = _stateStorage.State.PartitionClaims.Count();
        _divergencesBeforeFailure = _metrics.SumOf("chronicle-observer-claim-divergences");
    }

    async Task Because()
    {
        await _observer.PartitionFailed("partition", 42UL, ["boom"], "", FailureKind.Handling);
        await _observer.PartitionFailed("partition", 42UL, ["boom"], "", FailureKind.Handling);
    }

    [Fact] void should_have_held_the_claim_before() => _claimsBeforeFailure.ShouldEqual(1);
    [Fact] void should_release_the_claim() => _stateStorage.State.PartitionClaims.ShouldBeEmpty();
    [Fact] void should_keep_the_catch_up_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain("partition");
    [Fact] void should_not_measure_the_release_or_the_kept_hold_as_divergence() => _metrics.SumOf("chronicle-observer-claim-divergences").ShouldEqual(_divergencesBeforeFailure);
}
