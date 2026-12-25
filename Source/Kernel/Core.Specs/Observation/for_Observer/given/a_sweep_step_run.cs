// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing catch-up sweep step fixture, wired to a real observer and a shared event sequence.
/// </summary>
public class a_sweep_step_run : Jobs.for_HandleEventsForObserver.given.a_performing_job_step
{
    public async Task<JobStepResult> Run(IObserver observer, ObserverSubscription subscription, an_in_memory_event_sequence events, IObserverSubscriber subscriber)
    {
        _eventCursor.Current.Returns(events.Between(EventSequenceNumber.First, EventSequenceNumber.Max, null));
        _observerSubscriber.OnNext(Arg.Any<Concepts.Keys.Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.ArgAt<Concepts.Keys.Key>(0), call.ArgAt<IEnumerable<AppendedEvent>>(1), call.ArgAt<ObserverSubscriberContext>(2)));
        _jobStep.SetupForTesting(observer, subscription with { SubscriberType = typeof(Jobs.for_HandleEventsForObserver.given.ISomeObserverType) });
        _performState.ObserverKey = subscription.ObserverKey;
        _performState.EventObservationState = EventObservationState.Initial;
        var result = await _jobStep.InvokePerformStep(_performState);
        return result.Match(_ => _, exception => throw exception);
    }
}
