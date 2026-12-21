// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

/// <summary>
/// An ordinary client keeps the ordinary failed-partition retries, even for a discarded delivery.
/// </summary>
public class and_a_client_without_a_debugger_has_a_delivery_discarded : given.a_performing_job_step
{
    void Establish() =>
        _observerSubscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(Task.FromResult(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, new AbandonedDeliveryDiscarded().Message)));

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact]
    void should_keep_retrying_the_partition() =>
        _observer.Received(1).PartitionFailed(
            Arg.Any<Key>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            FailureKind.Handling,
            Arg.Any<FailedPartitionId?>(),
            Arg.Any<Guid?>(),
            WebhookDeliveryFailurePolicy.Retry);
}
