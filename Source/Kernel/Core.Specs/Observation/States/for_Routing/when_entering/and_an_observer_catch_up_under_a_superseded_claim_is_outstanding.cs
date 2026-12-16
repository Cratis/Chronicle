// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_Routing.when_entering;

public class and_an_observer_catch_up_under_a_superseded_claim_is_outstanding : given.a_partition_registered_by_the_observer_catch_up
{
    void Establish() => HasOutstandingJobs(ObserverCatchUpJob(WideClaimEpoch - 1));

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_release_the_catching_up_partition() => _resultingStoredState.CatchingUpPartitions.ShouldBeEmpty();
}
