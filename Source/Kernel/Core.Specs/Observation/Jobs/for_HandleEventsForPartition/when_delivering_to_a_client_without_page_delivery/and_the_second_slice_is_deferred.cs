// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_second_slice_is_deferred : given.a_client_without_page_delivery
{
    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 };
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), 3UL);
        _answer = (events, call) => Task.FromResult(call == 1
            ? ObserverSubscriberResult.Ok(events[^1])
            : new ObserverSubscriberResult(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = deferral });
        Deliver(typeof(IReactorObserverSubscriber), Enumerable.Range(1, 6).Select(_ => EventOfSize((ulong)_)).ToArray());
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_not_send_the_third_slice() => CallsAsText().ShouldEqual("1,2|3,4");
}
