// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing replay job fixture, preparing the single step of an observer that is replayed in one sweep.
/// </summary>
public class a_one_sweep_replay_job_run : Jobs.for_ReplayObserver.given.a_replay_observer_job
{
    public async Task<HandleEventsForObserverArguments> Prepare(ReplayObserverRequest request, ObserverSubscription subscription)
    {
        _observer.GetSubscription().Returns(subscription);
        var steps = await _job.PrepareStepsForTesting(request);
        return (HandleEventsForObserverArguments)steps.Single().Request;
    }
}
