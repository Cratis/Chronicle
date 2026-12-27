// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_delivering_to_a_client_without_page_delivery;

public class and_the_subscriber_returns_none : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;
    bool _cancelled;

    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 2 };
        _answer = (events, call) => call == 1
            ? ObserverSubscriberResult.Ok(events[^1])
            : new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty);
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10), EventOfSize(20), EventOfSize(30));
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        _cancelled = stepResult.TryGetError(out var error) && error.Cancelled;
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_not_send_the_remaining_slice() => CallsAsText().ShouldEqual("10|20");
    [Fact] void should_not_report_the_step_as_cancelled() => _cancelled.ShouldBeFalse();
    [Fact] void should_fail_the_partition_at_the_first_unacknowledged_event() => _observer.Received(1).PartitionFailed((Key)"module", (EventSequenceNumber)20UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
    [Fact] void should_preserve_the_handled_prefix() => _progress.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_not_advance_the_scan_watermark() => _progress.LastScannedEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
