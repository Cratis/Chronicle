// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_Routing.when_entering;

/// <summary>
/// A catch-up job resumed after the observer was reactivated or resubscribed still delivers to the partitions it
/// registered. Routing must not hand them back to live delivery while it does (#5406).
/// </summary>
public class and_the_resumed_observer_catch_up_still_owns_a_catching_up_partition : given.a_partition_registered_by_the_observer_catch_up
{
    void Establish() => HasOutstandingJobs(ObserverCatchUpJob(WideClaimEpoch));

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_keep_the_catching_up_partition_held() => _resultingStoredState.CatchingUpPartitions.ShouldContain(_catchingUpPartition);
    [Fact] void should_release_the_replaying_partition_without_a_job() => _resultingStoredState.ReplayingPartitions.ShouldBeEmpty();
}
