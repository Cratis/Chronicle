// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_an_acquired_catch_up_is_refused;

public class and_another_acquisition_is_pending : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly TaskCompletionSource _start = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _accepted;
    bool _preparingAfterRefusal;
    bool _pendingJobRegistered;

    void Because()
    {
        _turns.Complete(CatchUp());
        var superseded = _started[0];
        _jobsManager.GetJobs(Arg.Any<Cratis.Choreography.Storage.Jobs.JobQuery>())
            .Returns(Task.FromResult<System.Collections.Immutable.IImmutableList<Cratis.Choreography.Storage.Jobs.JobState>>([]));
        _starting = _ => _start.Task;
        var pending = CatchUp();
        _turns.RunUntilIdle();

        _turns.Complete(_turns.Call(async () => _accepted = await _observer.RegisterCatchingUpPartitions(superseded.Job, superseded.Request.OwnershipEpoch, [])));
        _turns.Complete(_turns.Call(async () => _preparingAfterRefusal = await _observer.IsPreparingCatchup()));
        _start.SetResult();
        _turns.Complete(pending);
        _pendingJobRegistered = RegisterWithItsClaim(1);
    }

    [Fact] void should_refuse_the_superseded_job() => _accepted.ShouldBeFalse();
    [Fact] void should_still_be_preparing() => _preparingAfterRefusal.ShouldBeTrue();
    [Fact] void should_not_start_another_job() => _started.Count.ShouldEqual(2);
    [Fact] void should_let_the_pending_job_register_its_scope() => _pendingJobRegistered.ShouldBeTrue();
}
