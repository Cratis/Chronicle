// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class registered_by_the_observer_catch_up : given.an_observer_with_a_stored_catch_up_hold
{
    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, null, new(HeldEpoch), _seededPosition, [])
        };
        await RestoreStoredHold(null);
    }

    Task Because() => RouteAndSettle();

    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_record_a_failure() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeFalse();
}
