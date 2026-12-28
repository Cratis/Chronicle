// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.given;

public abstract class a_failed_replay_partition_retry : an_ordinary_failed_partition_retry
{
    protected static readonly ReplayEpoch _replayEpoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000007205"));

    protected abstract EventSequenceNumber? ReplayUpTo { get; }

    async Task Establish()
    {
        await PrepareProjectionRetry(_partition, _replayEpoch, ReplayUpTo);
        var subscriber = await ActivateSubscriber();
        _projectionDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    protected Task ShouldDeliverWithoutARetryPosition() =>
        _projectionDelivery.Received(1).OnNext(
            _partition,
            Arg.Any<IEnumerable<AppendedEvent>>(),
            Arg.Is<ObserverSubscriberContext>(context =>
                context.ReplayEpoch == _replayEpoch && context.RetriesFailedPartition == true && context.RetryPosition == null));

    protected void ShouldHandleItAsAReplayRetry() => _handledContexts.All(_ => _.IsReplayRetry).ShouldBeTrue();

    protected void ShouldNotReportTheRetryAsFailed() =>
        _observer.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldBeEmpty();
}
