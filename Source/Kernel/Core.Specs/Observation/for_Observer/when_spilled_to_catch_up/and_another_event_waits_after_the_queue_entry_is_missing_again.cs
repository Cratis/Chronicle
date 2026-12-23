// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_another_event_waits_after_the_queue_entry_is_missing_again : given.an_observer_that_rejoined_the_queue_without_moving
{
    void Establish() =>
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns((EventSequenceNumber)7UL);

    Task Because() => ConcludeWithoutMovingWhileOffTheQueue();

    [Fact] void should_rejoin_the_physical_queue() => _queued.ShouldBeTrue();
    [Fact] async Task should_start_exactly_one_catch_up() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
