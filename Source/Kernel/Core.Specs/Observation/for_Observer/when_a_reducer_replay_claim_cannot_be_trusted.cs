// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reducer_replay_claim_cannot_be_trusted : given.a_reducer_with_a_missing_replay_job
{
    protected override void BeforeActivation() => _stateStorage.State = _stateStorage.State with
    {
        PartitionClaims = [Claim, new(null!, ClaimHolderKind.PartitionReplay, null, new(2), _heldBack, [])]
    };

    Task Because() => RouteAndRepair();

    [Fact] void should_still_fail_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_release_the_hold_without_a_wait() => IsHeld.ShouldBeFalse();
}
