// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_one_event_is_larger_than_the_byte_bound : given.a_client_without_page_delivery
{
    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 10 };
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(1), EventOfSize(2, 100), EventOfSize(3));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_it_alone() => CallsAsText().ShouldEqual("1|2|3");
}
