// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_catch_up_job_was_lost_with_its_silo : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish() => _log.Add(EventAt(11, "held"));

    async Task Because()
    {
        await _observer.RegisterCatchingUpPartitions(_job, null, ["held"]);
        await _observer.VerifyLiveSubscriptionAfterDeparture();
    }

    [Fact] async Task should_recover_through_routing() => await _jobsManager.Received().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
    [Fact] void should_not_deliver_a_run_owned_by_the_lost_job() => _delivered.ShouldBeEmpty();
}
