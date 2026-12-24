// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

[PerFactSpecificationLifecycle]
public class and_the_last_slice_is_not_fully_acknowledged : given.a_client_without_page_delivery
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_finish_without_coverage_proof(bool reportsPartialSuccess)
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 4 };
        _answer = (events, call) => Task.FromResult((call, reportsPartialSuccess) switch
        {
            (1, _) => ObserverSubscriberResult.Ok(events[^1]),
            (_, true) => ObserverSubscriberResult.Ok(events[0]),
            _ => new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty)
        });
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10), EventOfSize(20), EventOfSize(30), EventOfSize(40));

        var result = await _jobStep.InvokePerformStep(_performState);

        CallsAsText().ShouldEqual("10,20|30,40");
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        stepResult.TryGetError(out _).ShouldBeFalse();
        var progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
        progress.AllReadEventsAcknowledged.ShouldBeFalse();
    }
}
