// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_delivering_to_a_client_without_page_delivery;

public class and_the_remembered_state_is_large : given.a_reducer_client_without_page_delivery
{
    void Establish() => Configure(new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 }, stateSize: 4);

    async Task Because() => await Deliver(Events(3));

    [Fact] void should_bound_only_the_event_content() => CallsAsText().ShouldEqual("1,2|3");
}
