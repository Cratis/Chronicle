// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_the_move_is_found_while_leaving_a_state : given.an_observer_with_a_failing_leave
{
    readonly EventSequenceId _otherSequence = new("other-sequence");
    Exception? _callFailure;
    Exception? _turnFailure;

    async Task Because()
    {
        var transition = _observer.TransitionTo<Routing>();
        await _leaving.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _writes.BeforeWrite = () =>
        {
            _definition.State = _definition.State with { EventSequenceId = _otherSequence };
            return Task.FromException(new ObserverKeyDoesNotMatchDefinition(_observerKey, _otherSequence));
        };

        _callFailure = await Catch.Exception(() =>
            _observer.FailedPartitionPartiallyRecovered("partition", 43UL).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        _leave.SetResult();
        _transitionFailure = await Catch.Exception(() => transition.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        _turnFailure = await Catch.Exception(() => _silo.TimerRegistry.FireAllAsync().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] void should_complete_the_leave() => _transitionFailure.ShouldBeNull();
    [Fact] void should_leave_in_the_following_turn() => _turnFailure.ShouldBeNull();
    [Fact] async Task should_be_disconnected() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
}
