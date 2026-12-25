// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_refused_while_its_start_is_awaited;

/// <summary>
/// The job runs although the call starting it failed, so its identity is known only from the claim it was stamped with.
/// </summary>
public class and_the_start_fails_after_the_job_was_stamped : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly TaskCompletionSource _start = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly StartFailed _failure = new();
    Exception _error;
    bool _accepted;
    int _startedWhilePending;
    int _startedBeforeTick;
    bool _nextJobRegistered;

    void Because()
    {
        _starting = count => count == 1 ? _start.Task : Task.CompletedTask;
        var acquiring = CatchUp();
        _turns.RunUntilIdle();

        // Another grant takes the claim from the job, so it is refused under the claim it was started with.
        _turns.Complete(_turns.Call(() => _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 0UL)));
        _accepted = RegisterWithItsClaim(0);
        _startedWhilePending = _started.Count;
        _start.SetException(_failure);
        try
        {
            _turns.Complete(acquiring);
        }
        catch (Exception exception)
        {
            _error = exception;
        }

        _startedBeforeTick = _started.Count;
        _turns.Complete(_turns.Call(_observer.RunWatchdogAsync));
        _nextJobRegistered = _started.Count > 1 && RegisterWithItsClaim(_started.Count - 1);
    }

    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_leave_it_to_the_acquisition_while_it_is_pending() => _startedWhilePending.ShouldEqual(1);
    [Fact] void should_report_the_original_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_leave_it_to_the_watchdog() => _startedBeforeTick.ShouldEqual(1);
    [Fact] void should_start_one_new_catch_up() => _started.Count.ShouldEqual(2);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();

    sealed class StartFailed() : Exception("The job was started, but the call failed.");
}
