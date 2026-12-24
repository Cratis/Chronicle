// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_claims_can_not_be_restored;

[PerFactSpecificationLifecycle]
public class and_a_catch_up_hold_lost_its_claim_beside_a_readable_observer_wide_claim : given.an_observer_with_an_ownerless_partition_replay
{
    protected override void BeforeActivation() => _stateStorage.State = _stateStorage.State with
    {
        ReplayingPartitions = new HashSet<Key>(),
        CatchingUpPartitions = new HashSet<Key> { _partition },
        PartitionClaims = [new(null!, ClaimHolderKind.PartitionCatchUp, null, new(8UL), _heldBack, [])],
        ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, null, new(5UL), 51UL, [])
    };

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_partition_held_or_failed() =>
        (_stateStorage.State.CatchingUpPartitions.Contains(_partition) || Failed.Any(_ => _.Partition == _partition)).ShouldBeTrue();
}
