// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_finds_a_running_job_superseded_by_another;

public class and_its_partitions_are_registered : given.an_observer_behind_with_recorded_catch_up_jobs
{
    bool _registered;
    bool _preparing;

    void Because()
    {
        _turns.Complete(CatchUp());
        _registered = RegisterWithItsClaim(0);
        _turns.Complete(_turns.Call(async () =>
        {
            var epoch = await _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 5UL);
            _observer.AttachObserverWideJob(epoch!.Value, JobId.New());
        }));

        _turns.Complete(CatchUp());
        _turns.Complete(_turns.Call(async () => _preparing = await _observer.IsPreparingCatchup()));
    }

    [Fact] void should_have_registered_its_partitions() => _registered.ShouldBeTrue();
    [Fact] void should_only_hold_back_live_events_of_its_partitions() => _preparing.ShouldBeFalse();
    [Fact] void should_not_start_another_catch_up() => _started.Count.ShouldEqual(1);
}
