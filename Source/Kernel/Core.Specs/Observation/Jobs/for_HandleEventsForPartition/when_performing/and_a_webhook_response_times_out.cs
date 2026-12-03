// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_a_webhook_response_times_out : given.a_performing_job_step
{
    const string EventSourceMarker = "event-source-in-webhook-grain-key";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_omit_the_event_source_from_the_recorded_failure_reason(bool drainTimesOut)
    {
        var subscriber = Substitute.For<IWebhookObserverSubscriber>();
        var subscriberKey = ObserverSubscriberKey.FromObserverKey(_performState.ObserverKey, EventSourceMarker, SiloAddress.Zero.ToParsableString());
        var responseTimeout = new TimeoutException($"No response from grain '{subscriberKey}'");
        Exception dispatchFailure = drainTimesOut ? new InvalidOperationException() : responseTimeout;
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ObserverSubscriberResult>(dispatchFailure));
        subscriber.Drain().Returns(drainTimesOut ? Task.FromException(responseTimeout) : Task.CompletedTask);
        _performState.Partition = EventSourceMarker;
        _jobStep.SetupForTesting(_observer, subscriber, EventSourceMarker);

        await _jobStep.InvokePerformStep(_performState);

        await _observer.Received(1).PartitionFailed(
            EventSourceMarker,
            first_event_sequence_number,
            Arg.Is<IEnumerable<string>>(messages => !string.IsNullOrWhiteSpace(messages.FirstOrDefault()) &&
                messages.All(message => !message.Contains(EventSourceMarker))),
            string.Empty,
            FailureKind.Timeout,
            null,
            null,
            WebhookDeliveryFailurePolicy.Retry);
    }
}
