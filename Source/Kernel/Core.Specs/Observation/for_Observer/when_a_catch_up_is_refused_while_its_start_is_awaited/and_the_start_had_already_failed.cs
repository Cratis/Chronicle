// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_refused_while_its_start_is_awaited;

/// <summary>
/// The refusal arrives when no acquisition is in flight any more, so it is recovered from at once rather than on a watchdog tick.
/// </summary>
public class and_the_start_had_already_failed : given.an_observer_behind_with_recorded_catch_up_jobs
{
    bool _failed;
    bool _accepted;
    int _startedAfterRefusal;
    bool _nextJobRegistered;

    void Because()
    {
        _starting = count => count == 1 ? Task.FromException(new StartFailed()) : Task.CompletedTask;
        var acquiring = CatchUp();
        _turns.RunUntilIdle();
        _failed = acquiring.IsFaulted;

        // Another grant takes the claim from the job, so it is refused under the claim it was started with.
        _turns.Complete(_turns.Call(() => _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 0UL)));
        _accepted = RegisterWithItsClaim(0);
        _startedAfterRefusal = _started.Count;
        _nextJobRegistered = _started.Count > 1 && RegisterWithItsClaim(_started.Count - 1);
    }

    [Fact] void should_fail_the_catch_up() => _failed.ShouldBeTrue();
    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_start_one_new_catch_up() => _startedAfterRefusal.ShouldEqual(2);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();

    sealed class StartFailed() : Exception("The job was started, but the call failed.");
}
