// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

[PerFactSpecificationLifecycle]
public class and_the_subscriber_returns_none : given.a_client_without_page_delivery
{
    [Theory]
    [InlineData(false, ulong.MaxValue, 10UL, 20UL)]
    [InlineData(true, ulong.MaxValue, 10UL, 20UL)]
    [InlineData(true, 20UL, 20UL, 30UL)]
    [InlineData(true, 30UL, 20UL, 30UL)]
    public async Task should_fail_at_the_first_unacknowledged_event(bool isLastSlice, ulong claimed, ulong lastHandled, ulong failedAt)
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = isLastSlice ? 4 : 2 };
        _answer = (events, call) => Task.FromResult(call == 1
            ? ObserverSubscriberResult.Ok(events[^1])
            : new ObserverSubscriberResult(ObserverSubscriberState.None, new(claimed), [], string.Empty));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10, 1), EventOfSize(20), EventOfSize(30));

        var result = await _jobStep.InvokePerformStep(_performState);

        CallsAsText().ShouldEqual(isLastSlice ? "10|20,30" : "10|20");
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        (stepResult.TryGetError(out var error) && !error.Cancelled).ShouldBeTrue();
        var progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
        progress.LastHandledEventSequenceNumber.ShouldEqual(new EventSequenceNumber(lastHandled));
        progress.LastScannedEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        await _observer.Received(1).PartitionFailed(
            _performState.Partition, new(failedAt), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
    }
}
