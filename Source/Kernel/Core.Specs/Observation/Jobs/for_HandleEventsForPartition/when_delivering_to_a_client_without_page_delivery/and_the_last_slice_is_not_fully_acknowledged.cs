// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_last_slice_is_not_fully_acknowledged : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;
    bool _succeeded;

    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 4 };
        _answer = (events, call) => Task.FromResult(ObserverSubscriberResult.Ok(call == 1 ? events[^1] : events[0]));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10), EventOfSize(20), EventOfSize(30), EventOfSize(40));
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        _succeeded = !stepResult.TryGetError(out _);
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_deliver_both_slices() => CallsAsText().ShouldEqual("10,20|30,40");
    [Fact] void should_succeed() => _succeeded.ShouldBeTrue();
    [Fact] void should_not_prove_coverage() => _progress.AllReadEventsAcknowledged.ShouldBeFalse();
}
