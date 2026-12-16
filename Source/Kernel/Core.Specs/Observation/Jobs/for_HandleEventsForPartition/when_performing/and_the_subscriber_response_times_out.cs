// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_subscriber_response_times_out : given.a_performing_job_step
{
    const string EventSourceMarker = "event-source-in-subscriber-grain-key";

    void Establish()
    {
        _performState.Partition = EventSourceMarker;
        var subscriberKey = ObserverSubscriberKey.FromObserverKey(_performState.ObserverKey, EventSourceMarker, SiloAddress.Zero.ToParsableString());
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ => Task.FromException<ObserverSubscriberResult>(new TimeoutException($"No response from grain '{subscriberKey}'")));
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        await TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(_observer, stepResult, new JsonSerializerOptions(), NullLogger.Instance);
    }

    [Fact]
    void should_omit_the_event_source_from_the_retry_warning_reason()
    {
        var warning = WarningCapture.Warnings.Single(warning => warning.Event.Name == "RetryingAfterTimeout");
        var reason = (string)warning.Fields["Reason"];
        string.IsNullOrWhiteSpace(reason).ShouldBeFalse();
        Assert.DoesNotContain(EventSourceMarker, reason);
    }

    [Fact]
    async Task should_omit_the_event_source_from_the_recorded_failure_reason() =>
        await _observer.Received(1).PartitionFailedWithDeliveryFence(
            EventSourceMarker,
            first_event_sequence_number,
            Arg.Is<IEnumerable<string>>(messages => !string.IsNullOrWhiteSpace(messages.FirstOrDefault()) &&
                messages.All(message => !message.Contains(EventSourceMarker))),
            string.Empty,
            FailureKind.Timeout,
            default);
}
