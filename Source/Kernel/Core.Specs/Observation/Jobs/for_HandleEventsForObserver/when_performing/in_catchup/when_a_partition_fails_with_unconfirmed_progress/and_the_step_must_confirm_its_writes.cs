// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_catchup.when_a_partition_fails_with_unconfirmed_progress;

public class and_the_step_must_confirm_its_writes : given.a_step_with_a_failed_delivery
{
    [Theory]
    [InlineData(ObserverSubscriberState.Failed)]
    [InlineData(ObserverSubscriberState.Disconnected)]
    [InlineData(null)]
    public async Task should_confirm_before_recording_without_saving_progress(ObserverSubscriberState? state)
    {
        ArrangeFailedDelivery(state);
        var confirmations = 0;
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false)
            .Returns(_ =>
            {
                confirmations++;
                return Task.FromResult(Windows(Guid.Empty));
            });
        var confirmationsAtReport = 0;
        var checkpointAtReport = EventSequenceNumber.Max;
        _observer.When(_ => _.PartitionFailed((Key)"module", (EventSequenceNumber)3UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>()))
            .Do(_ =>
            {
                confirmationsAtReport = confirmations;
                checkpointAtReport = _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber;
            });

        await _jobStep.InvokePerformStep(_performState);

        confirmationsAtReport.ShouldEqual(2);
        checkpointAtReport.ShouldEqual(EventSequenceNumber.Unavailable);
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
        await _observer.Received(1).PartitionFailed((Key)"module", (EventSequenceNumber)3UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_leave_the_partition_and_checkpoint_alone_when_the_window_cannot_be_confirmed(bool replaced)
    {
        ArrangeFailedDelivery(ObserverSubscriberState.Failed);
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            Task.FromResult(Windows(Guid.Empty)),
            replaced ? Task.FromResult(Windows(Guid.NewGuid())) : Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(new ObserverFlushFailed()));

        var outcome = await _jobStep.InvokePerformStep(_performState);

        await _observer.DidNotReceive().PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>());
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        outcome.TryGetResult(out var result).ShouldBeTrue();
        result.TryGetError(out _).ShouldBeTrue();
    }
}
