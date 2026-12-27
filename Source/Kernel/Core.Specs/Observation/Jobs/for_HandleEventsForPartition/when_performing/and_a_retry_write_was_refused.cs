// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_a_retry_write_was_refused : given.a_performing_job_step
{
    void Establish()
    {
        _performState.EpisodeId = FailedPartitionId.New();
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(10UL)]);
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Retry was refused") with { RefusedRetry = (10UL, 12UL) });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_park_the_failure_at_the_refused_event() => _observer.Received(1).PartitionFailed(
        (Key)"some-partition", (EventSequenceNumber)10UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling,
        _performState.EpisodeId, _performState.DeferralId, WebhookDeliveryFailurePolicy.ParkPartition);
}
