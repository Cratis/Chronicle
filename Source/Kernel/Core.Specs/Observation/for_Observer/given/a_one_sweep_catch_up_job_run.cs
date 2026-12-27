// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing catch-up job fixture, preparing the single step of an observer that is caught up in one sweep.
/// </summary>
public class a_one_sweep_catch_up_job_run : Jobs.for_CatchUpObserver.given.a_catch_up_observer_job
{
    public async Task<HandleEventsForObserverArguments> Prepare(CatchUpObserverRequest request, ObserverSubscription subscription)
    {
        _observer.GetSubscription().Returns(subscription);
        _request = request;
        await StartAndLetTheStepsCome();
        return (HandleEventsForObserverArguments)_job.PreparedSteps!.Single().Request;
    }
}
