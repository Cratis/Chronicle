// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

public class a_step_with_a_failed_delivery : a_debouncing_job_step
{
    protected void ArrangeFailedDelivery(ObserverSubscriberState? state, bool namesWrite = false)
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var position = call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber;
                if (position != (EventSequenceNumber)3UL)
                {
                    return Task.FromResult(ObserverSubscriberResult.Ok(position));
                }

                if (state is null)
                {
                    return Task.FromException<ObserverSubscriberResult>(new InvalidOperationException("Subscriber failure"));
                }

                var answer = new ObserverSubscriberResult(state.Value, EventSequenceNumber.Unavailable, ["Subscriber failure"], string.Empty);
                return Task.FromResult(namesWrite ? answer with { FailedPartition = (Key)"module", FailedAt = position } : answer);
            });
    }

    protected static IReadOnlyDictionary<SiloAddress, Guid[]> Windows(Guid window) => new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [window] };
}
