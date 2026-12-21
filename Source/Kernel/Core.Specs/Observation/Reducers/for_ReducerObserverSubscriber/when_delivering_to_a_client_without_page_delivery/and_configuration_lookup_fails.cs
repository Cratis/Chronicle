// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_delivering_to_a_client_without_page_delivery;

public class and_configuration_lookup_fails : given.a_reducer_client_without_page_delivery
{
    void Establish()
    {
        Configure(new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 2 });
        _configuration.GetFor(Arg.Any<string>()).Returns(Task.FromException<Observers>(new InvalidOperationException("Configuration unavailable")));
    }

    async Task Because() => await Deliver(Events(3));

    [Fact] void should_still_deliver_successfully() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_deliver_all_events_in_one_call() => CallsAsText().ShouldEqual("1,2,3");
}
