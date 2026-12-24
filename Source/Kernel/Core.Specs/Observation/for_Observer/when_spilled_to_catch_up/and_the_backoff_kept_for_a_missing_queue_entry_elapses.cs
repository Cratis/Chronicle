// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_backoff_kept_for_a_missing_queue_entry_elapses : given.an_observer_that_rejoined_the_queue_without_moving
{
    async Task Establish()
    {
        await ConcludeWithoutMovingWhileOffTheQueue();
        _queued.ShouldBeFalse();
    }

    Task Because() => _silo.TimerRegistry.FireAllAsync();

    [Fact] void should_rejoin_the_physical_queue() => _queued.ShouldBeTrue();
    [Fact] async Task should_catch_up_from_the_waiting_event() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(
            Arg.Is<CatchUpObserverRequest>(_ => _.FromEventSequenceNumber == (EventSequenceNumber)1UL));
}
