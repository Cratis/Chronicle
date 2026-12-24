// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_claims_can_not_be_restored;

/// <summary>
/// The held partition's own job disappeared, and routing has not run since the observer was activated.
/// </summary>
public class and_a_running_catch_up_concludes_before_it_is_adopted : given.an_observer_whose_claims_can_not_be_restored
{
    void Establish() => HasOutstandingJobs();

    Task Because() => _observer.CaughtUp(_job, 150UL, 150UL);

    [Fact] void should_keep_the_hold_whose_own_job_disappeared() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_held);
}
