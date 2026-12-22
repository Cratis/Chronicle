// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_refused_while_its_start_is_awaited;

/// <summary>
/// The refused job is still listed as running when the second catch-up is admitted, and nobody has recovered from its refusal.
/// </summary>
public class and_another_catch_up_waits_for_admission : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly TaskCompletionSource _start = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IDisposable?> _laterAdmission = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _accepted;
    int _startedBeforeAdmission;
    bool _nextJobRegistered;

    protected override ICatchUpAdmission CreateCatchUpAdmission()
    {
        var admission = Substitute.For<ICatchUpAdmission>();
        admission.TryAdmit(Arg.Any<ObserverKey>(), Arg.Any<int>(), Arg.Any<ulong>()).Returns(
            _ => Task.FromResult<IDisposable?>(Substitute.For<IDisposable>()),
            _ => _laterAdmission.Task);
        return admission;
    }

    void Because()
    {
        _starting = count => count == 1 ? _start.Task : Task.CompletedTask;
        var acquiring = CatchUp();
        var waiting = CatchUp();
        _turns.RunUntilIdle();
        _accepted = RegisterWithoutItsClaim(0);
        _start.SetResult();
        _turns.Complete(acquiring);
        _startedBeforeAdmission = _started.Count;
        _laterAdmission.SetResult(Substitute.For<IDisposable>());
        _turns.Complete(waiting);
        _nextJobRegistered = _started.Count > 1 && RegisterWithItsClaim(_started.Count - 1);
    }

    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_leave_it_to_the_waiting_catch_up() => _startedBeforeAdmission.ShouldEqual(1);
    [Fact] void should_start_a_new_job_rather_than_adopt_the_refused_one() => _started.Count.ShouldEqual(2);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();
}
