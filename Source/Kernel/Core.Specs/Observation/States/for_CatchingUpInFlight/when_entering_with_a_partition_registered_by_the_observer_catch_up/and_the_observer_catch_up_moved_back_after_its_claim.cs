// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_CatchingUpInFlight.when_entering_with_a_partition_registered_by_the_observer_catch_up;

/// <summary>
/// The observer moved back while the claim was stored, so the job started before the position in its claim.
/// </summary>
public class and_the_observer_catch_up_moved_back_after_its_claim : given.a_partition_registered_by_the_observer_catch_up
{
    void Establish() => _storedState = _storedState with
    {
        ObserverWideClaim = _storedState.ObserverWideClaim! with { ResumePosition = 43UL }
    };

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_not_start_a_partition_catch_up() => ShouldStartNoPartitionCatchUp();
}
