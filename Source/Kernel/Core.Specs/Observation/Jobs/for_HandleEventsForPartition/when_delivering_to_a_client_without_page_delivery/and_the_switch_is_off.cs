// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_switch_is_off : given.a_client_without_page_delivery
{
    void Establish()
    {
        _observersConfig = new Observers { MaxBytesPerSubscriberCall = 5 };
        Deliver(typeof(IReactorObserverSubscriber), Enumerable.Range(1, 5).Select(_ => EventOfSize((ulong)_)).ToArray());
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_send_one_call() => CallsAsText().ShouldEqual("1,2,3,4,5");
}
