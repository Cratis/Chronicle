// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_unsubscribing_while_catch_up_is_leaving_a_state : given.an_unsubscribe_interleaving_with_catch_up
{
    bool _leaveStarted;
    bool _unsubscribeWaited;

    void Because()
    {
        var (unsubscribe, caughtUp) = InterleaveWithLeaving(_observer.Unsubscribe);
        _leaveStarted = _appendedEventsQueues.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IAppendedEventsQueues.Unsubscribe));

        ResumeJobLookup();
        _unsubscribeWaited = !unsubscribe.IsCompleted;

        _leave.SetResult();
        _turns.Complete(unsubscribe, caughtUp);
    }

    [Fact] void should_have_started_leaving_before_unsubscribe_could_proceed() => _leaveStarted.ShouldBeTrue();
    [Fact] void should_wait_for_the_leave_to_finish() => _unsubscribeWaited.ShouldBeTrue();
    [Fact] async Task should_enter_disconnected() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
    [Fact] async Task should_be_unsubscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
