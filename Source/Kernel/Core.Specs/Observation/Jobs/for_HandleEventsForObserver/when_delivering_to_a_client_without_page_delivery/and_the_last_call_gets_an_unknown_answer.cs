// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_delivering_to_a_client_without_page_delivery;

[PerFactSpecificationLifecycle]
public class and_the_last_call_gets_an_unknown_answer : given.a_client_without_page_delivery
{
    [Theory]
    [InlineData(ObserverSubscriberState.None, 1, 10UL)]
    [InlineData((ObserverSubscriberState)99, 1, 10UL)]
    [InlineData(ObserverSubscriberState.Deferred, 1, 10UL)]
    [InlineData(ObserverSubscriberState.None, 2, 20UL)]
    public async Task should_fail_the_partition_without_passing_the_events(ObserverSubscriberState answer, int eventCount, ulong failedAt)
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 2 };
        _answer = (events, call) => call < eventCount
            ? ObserverSubscriberResult.Ok(events[^1])
            : new ObserverSubscriberResult(answer, EventSequenceNumber.Unavailable, [], string.Empty);
        Deliver(typeof(IReactorObserverSubscriber), [.. Enumerable.Range(1, eventCount).Select(_ => EventOfSize((ulong)_ * 10))]);

        var result = await _jobStep.InvokePerformStep(_performState);

        result.TryGetResult(out var stepResult).ShouldBeTrue();
        (stepResult.TryGetError(out var error) && !error.Cancelled).ShouldBeTrue();
        HandleEventsStepResults.ReadProgress(stepResult, new())!.LastScannedEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        await _observer.Received(1).PartitionFailed(
            (Key)"module",
            new(failedAt),
            Arg.Is<IEnumerable<string>>(messages => messages.Single() == "The subscriber answered with an unknown state"),
            Arg.Any<string>(),
            FailureKind.Handling);
    }
}
