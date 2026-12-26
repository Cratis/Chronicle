// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up.given;

public class an_observer_that_rejoined_the_queue_without_moving : an_observer_settling_after_zero_work
{
    async Task Establish()
    {
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)100UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns((EventSequenceNumber)1UL);
        await ConcludeWithoutMovingWhileOffTheQueue();
        _queued.ShouldBeTrue();
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
        _jobsManager.ClearReceivedCalls();
    }

    /// <summary>
    /// Concludes a catch-up. Every round comes from a job of its own, as the same report from the same job is a repeat.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected Task ConcludeWithoutMovingWhileOffTheQueue()
    {
        _queued = false;
        var reporting = _jobId;
        _jobId = JobId.New();
        return _observer.CaughtUp(reporting, 0UL);
    }
}
