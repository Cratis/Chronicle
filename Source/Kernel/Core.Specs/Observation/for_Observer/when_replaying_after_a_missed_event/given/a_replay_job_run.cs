// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_after_a_missed_event.given;

/// <summary>
/// The existing replay job fixture, used to prepare the steps of the request the observer started.
/// </summary>
public class a_replay_job_run : Jobs.for_ReplayObserver.given.a_replay_observer_job
{
    public EventSequenceNumber LastEvent => _lastEvent;

    public async Task<HandleEventsForPartitionArguments> PrepareFor(ReplayObserverRequest request, Key partition)
    {
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(CreateKeys(partition));
        var steps = await _job.PrepareStepsForTesting(request);
        return (HandleEventsForPartitionArguments)steps.Single().Request;
    }
}
