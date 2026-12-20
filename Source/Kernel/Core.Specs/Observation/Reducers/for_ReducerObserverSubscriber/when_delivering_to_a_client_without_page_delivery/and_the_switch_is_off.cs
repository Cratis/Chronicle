// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_delivering_to_a_client_without_page_delivery;

public class and_the_switch_is_off : given.a_reducer_client_without_page_delivery
{
    void Establish() => Configure(new Observers { MaxBytesPerSubscriberCall = 5 });

    async Task Because() => await Deliver(Events(5));

    [Fact] void should_send_one_call() => CallsAsText().ShouldEqual("1,2,3,4,5");
}
