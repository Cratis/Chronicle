// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_finds_a_running_job_superseded_by_another;

public class and_the_owner_is_running_as_well : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly JobId _superseded = JobId.New();
    bool _registered;
    bool _preparing;

    void Because()
    {
        _turns.Complete(CatchUp());
        _registered = RegisterWithItsClaim(0);
        var request = _started[0].Request;
        _started.Insert(0, (_superseded, request with { OwnershipEpoch = request.OwnershipEpoch!.Value + 100 }));

        _turns.Complete(CatchUp());
        _turns.Complete(_turns.Call(async () => _preparing = await _observer.IsPreparingCatchup()));
    }

    [Fact] void should_have_registered_the_scope_of_the_owner() => _registered.ShouldBeTrue();
    [Fact] void should_not_hold_live_events_back_any_more() => _preparing.ShouldBeFalse();
    [Fact] void should_not_start_another_catch_up() => _started.Count.ShouldEqual(2);
    [Fact] void should_not_stop_any_job() => _jobsManager.DidNotReceive().Stop(Arg.Any<JobId>());
}
