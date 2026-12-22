// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_events_exceed_the_byte_bound : given.a_client_without_page_delivery
{
    Catch<JobStepResult> _result;

    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 };
        Deliver(typeof(IReactorObserverSubscriber), Enumerable.Range(1, 5).Select(_ => EventOfSize((ulong)_)).ToArray());
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_send_several_calls_in_order_without_dropping_any() => CallsAsText().ShouldEqual("1,2|3,4|5");

    [Fact] void should_complete_the_step() => _result.TryGetResult(out _).ShouldBeTrue();
}
