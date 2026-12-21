// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_delivering_to_a_client_without_page_delivery;

public class and_the_delivery_is_live : given.a_reducer_client_without_page_delivery
{
    void Establish() => Configure(new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 });

    async Task Because() => await Deliver(Events(5), ObservationOrigin.Live);

    [Fact] void should_send_one_call() => CallsAsText().ShouldEqual("1,2,3,4,5");
}
