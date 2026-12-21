// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_delivering_to_a_client_without_page_delivery;

public class and_a_catch_up_exceeds_the_byte_bound : given.a_reducer_client_without_page_delivery
{
    void Establish() => Configure(new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 });

    async Task Because() => await Deliver(Events(5));

    [Fact] void should_send_several_calls_in_order_without_dropping_any() => CallsAsText().ShouldEqual("1,2|3,4|5");
    [Fact] void should_report_the_last_event_as_handled() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)5UL);
}
