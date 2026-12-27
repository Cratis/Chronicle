// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

[PerFactSpecificationLifecycle]
public class and_a_retry_write_was_refused : given.a_performing_job_step
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_park_only_when_the_retry_refusal_is_known(bool refusalKnown)
    {
        _performState.EpisodeId = FailedPartitionId.New();
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(10UL)]);
        var answer = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Retry was refused");
        if (refusalKnown) answer = answer with { RefusedRetry = (10UL, 12UL) };
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(answer);

        await _jobStep.InvokePerformStep(_performState);

        await _observer.Received(1).PartitionFailed(
            (Key)"some-partition", (EventSequenceNumber)10UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling,
            _performState.EpisodeId, _performState.DeferralId,
            refusalKnown ? WebhookDeliveryFailurePolicy.ParkPartition : WebhookDeliveryFailurePolicy.Retry);
    }
}
