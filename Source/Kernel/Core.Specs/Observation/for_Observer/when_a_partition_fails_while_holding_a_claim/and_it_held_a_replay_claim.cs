// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_fails_while_holding_a_claim;

public class and_it_held_a_replay_claim : for_Observer.given.an_observer_with_metrics
{
    protected override Configuration.Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0 };

    async Task Establish() => await _observer.GrantPartitionsBeforeStart(["partition"], ClaimHolderKind.PartitionReplay, 42UL);

    async Task Because() => await _observer.PartitionFailed("partition", 42UL, ["boom"], "", FailureKind.Handling);

    [Fact] void should_keep_the_replay_claim() => _stateStorage.State.PartitionClaims.Single().Holder.ShouldEqual(ClaimHolderKind.PartitionReplay);
}
