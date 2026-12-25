// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_an_acquired_catch_up_is_refused;

public class and_no_other_catch_up_owns_the_observer : given.an_observer_behind_with_recorded_catch_up_jobs
{
    bool _accepted;
    int _startedAfterRefusal;
    int _startedAfterRepeatedRefusal;
    bool _nextJobRegistered;

    void Because()
    {
        _turns.Complete(CatchUp());
        _accepted = RegisterWithoutItsClaim(0);
        _startedAfterRefusal = _started.Count;
        RegisterWithoutItsClaim(0);
        _startedAfterRepeatedRefusal = _started.Count;
        _nextJobRegistered = _started.Count > 1 && RegisterWithItsClaim(_started.Count - 1);
    }

    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_start_one_new_catch_up() => _startedAfterRefusal.ShouldEqual(2);
    [Fact] void should_recover_once_from_the_same_refused_job() => _startedAfterRepeatedRefusal.ShouldEqual(2);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();
}
