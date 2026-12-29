// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_an_event_is_appended_while_the_observer_is_off_the_queue : given.an_observer_that_rejoined_the_queue_without_moving
{
    async Task Establish()
    {
        await ConcludeWithoutMovingWhileOffTheQueue();
        _queued.ShouldBeFalse();
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)101UL);
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();

        // The catch-up reads everything up to the new tail, and nothing is appended after it.
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(EventSequenceNumber.Unavailable);
        await _observer.CaughtUp(_jobId, 101UL, 101UL);
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_read_it_in_exactly_one_catch_up() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
    [Fact] void should_move_past_it() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)102UL);
    [Fact] void should_be_on_the_physical_queue() => _queued.ShouldBeTrue();
}
