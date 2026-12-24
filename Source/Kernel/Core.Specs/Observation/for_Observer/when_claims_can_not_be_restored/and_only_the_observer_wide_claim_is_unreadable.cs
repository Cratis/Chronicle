// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_claims_can_not_be_restored;

[PerFactSpecificationLifecycle]
public class and_only_the_observer_wide_claim_is_unreadable : given.an_observer_with_an_ownerless_partition_replay
{
    protected override void BeforeActivation() => _stateStorage.State = _stateStorage.State with
    {
        ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, null, null!, 45UL, [])
    };

    Task Because() => RouteAndRepair();

    [Fact] void should_fail_the_held_partition_after_the_position_of_the_row() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
}
