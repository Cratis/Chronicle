// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_an_acquired_catch_up_is_refused;

public class and_an_earlier_catch_up_moved_the_position : given.an_observer_with_a_concluding_catch_up
{
    bool _accepted;
    bool _nextJobRegistered;

    void Because()
    {
        _turns.Complete(ConcludeFirstJob());
        _turns.Complete(CatchUp());
        _accepted = RegisterWithoutItsClaim(1);
        _nextJobRegistered = RegisterAndConcludeLatestJob();
    }

    [Fact] void should_have_registered_the_earlier_job() => _firstJobRegistered.ShouldBeTrue();
    [Fact] void should_have_started_the_refused_job_from_the_waiting_event() => StartOf(1).ShouldEqual(_waitingEvent);
    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_start_one_new_catch_up() => _started.Count.ShouldEqual(3);
    [Fact] void should_start_the_new_catch_up_from_the_waiting_event() => StartOf(2).ShouldEqual(_waitingEvent);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();
    [Fact] void should_have_handled_the_waiting_event() => _writes.State.LastHandledEventSequenceNumber.ShouldEqual(_waitingEvent);
    [Fact] void should_move_past_the_waiting_event() => _writes.State.NextEventSequenceNumber.ShouldEqual(_waitingEvent.Next());
}
