// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing replay job fixture, wired to a shared event sequence.
/// </summary>
public class a_replay_job_run : Jobs.for_ReplayObserver.given.a_replay_observer_job
{
    /// <summary>
    /// Lets the job prepare its steps.
    /// </summary>
    /// <param name="request">The request the observer started the job with.</param>
    /// <param name="events">The events of the sequence.</param>
    /// <returns>What each step was asked to do.</returns>
    public async Task<HandleEventsForPartitionArguments[]> Prepare(ReplayObserverRequest request, an_in_memory_event_sequence events)
    {
        events.Serve(_eventSequenceStorage);
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call => CreateKeys(
            [.. events.Between(call.Arg<EventSequenceNumber>(), EventSequenceNumber.Max, null).Select(_ => (Key)_.Context.EventSourceId.Value).Distinct()]));

        var steps = await _job.PrepareStepsForTesting(request with { ObserverType = ObserverType.Reactor });
        return [.. steps.Select(_ => (HandleEventsForPartitionArguments)_.Request)];
    }
}
