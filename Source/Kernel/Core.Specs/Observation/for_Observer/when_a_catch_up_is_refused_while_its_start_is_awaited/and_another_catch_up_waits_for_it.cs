// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_refused_while_its_start_is_awaited;

public class and_another_catch_up_waits_for_it : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly TaskCompletionSource _start = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _accepted;
    int _startedWhilePending;
    bool _nextJobRegistered;

    void Because()
    {
        _starting = count => count == 1 ? _start.Task : Task.CompletedTask;
        var acquiring = CatchUp();
        _turns.RunUntilIdle();
        var waiting = CatchUp();
        _turns.RunUntilIdle();
        _accepted = RegisterWithoutItsClaim(0);
        _startedWhilePending = _started.Count;
        _start.SetResult();
        _turns.Complete(acquiring, waiting);
        _nextJobRegistered = _started.Count > 1 && RegisterWithItsClaim(_started.Count - 1);
    }

    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_leave_it_to_the_acquisition_while_it_is_pending() => _startedWhilePending.ShouldEqual(1);
    [Fact] void should_start_one_new_catch_up_once_acquired() => _started.Count.ShouldEqual(2);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();
}
