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
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(null, false, true)]
    public async Task should_park_only_when_the_step_is_marked_and_the_retry_refusal_is_known(bool? marked, bool positionKnown, bool refusalKnown)
    {
        _performState.EpisodeId = FailedPartitionId.New();
        _performState.RetriesFailedPartition = marked;
        if (positionKnown)
        {
            _performState.RetryPositionCaptured = true;
            _performState.RetryPositionDestination = "read model";
            _performState.RetryPosition = 12UL;
        }
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(10UL)]);
        var answer = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Retry was refused");
        if (refusalKnown) answer = answer with { RefusedRetry = (10UL, 12UL) };
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(answer);

        await _jobStep.InvokePerformStep(_performState);

        await _observer.Received(1).PartitionFailed(
            (Key)"some-partition", (EventSequenceNumber)10UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling,
            _performState.EpisodeId, _performState.DeferralId,
            marked == true && positionKnown && refusalKnown ? WebhookDeliveryFailurePolicy.ParkPartition : WebhookDeliveryFailurePolicy.Retry);
    }

    [Fact]
    public async Task should_deliver_to_a_subscriber_without_a_read_model_without_a_saved_position()
    {
        _performState.RetriesFailedPartition = true;
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(first_event_sequence_number));

        await _jobStep.InvokePerformStep(_performState);

        await _observerSubscriber.Received(1).OnNext(
            _performState.Partition, Arg.Any<IEnumerable<AppendedEvent>>(),
            Arg.Is<ObserverSubscriberContext>(context => context.RetriesFailedPartition == true &&
                context.RetryPosition == null && context.RetryPositionDestination == null));
        _stateStorage.State.RetryPositionCaptured.ShouldBeFalse();
    }
}
