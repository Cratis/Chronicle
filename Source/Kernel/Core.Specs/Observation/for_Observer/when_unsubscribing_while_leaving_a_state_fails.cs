// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_unsubscribing_while_leaving_a_state_fails : given.an_unsubscribe_interleaving_with_catch_up
{
    readonly InvalidOperationException _failure = new();
    Exception? _caughtUpError;

    async Task Because()
    {
        var (unsubscribe, caughtUp) = InterleaveWithLeaving(_observer.Unsubscribe);
        ResumeJobLookup();
        _leave.SetException(_failure);

        _turns.Complete(unsubscribe);
        var caughtUpOutcome = Catch.Exception(() => caughtUp);
        _turns.Complete(caughtUpOutcome);
        _caughtUpError = await caughtUpOutcome;
    }

    [Fact] void should_propagate_the_leave_failure_to_the_catch_up_reporter() => ReferenceEquals(_caughtUpError, _failure).ShouldBeTrue();
    [Fact] async Task should_disconnect_the_observer() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
}
