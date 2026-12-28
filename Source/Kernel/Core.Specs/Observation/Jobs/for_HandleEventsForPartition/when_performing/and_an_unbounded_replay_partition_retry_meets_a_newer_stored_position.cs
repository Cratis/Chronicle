// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// The retry of a partition that failed in a whole-observer replay starts at the failed event, so the reducer is not rebuilt.
/// The read model already holds a newer event, and the retry still delivers instead of being refused.
/// </summary>
public class and_an_unbounded_replay_partition_retry_meets_a_newer_stored_position : given.an_ordinary_failed_partition_retry
{
    static readonly ReplayEpoch _replayEpoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000007205"));
    EventSequenceNumber? _completedAt;

    async Task Establish()
    {
        await PrepareReducerRetry(_replayEpoch);
        var subscriber = await ActivateReducerSubscriber();
        _reducerDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
    }

    async Task Because()
    {
        var performed = await _jobStep.InvokePerformStep(_stateStorage.State);
        if (performed.TryGetResult(out var stepResult) &&
            stepResult!.TryGetFullResult<HandleEventsForPartitionResult>(out var result, out _, new JsonSerializerOptions()))
        {
            _completedAt = result!.LastHandledEventSequenceNumber;
        }
    }

    [Fact] Task should_deliver_without_a_retry_position() => _reducerDelivery.Received(1).OnNext(
        _partition,
        Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == _failedAt),
        Arg.Is<ObserverSubscriberContext>(context =>
            context.ReplayEpoch == _replayEpoch && context.RetriesFailedPartition == true && context.RetryPosition == null));

    [Fact] void should_not_refuse_the_retry() =>
        _observer.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldBeEmpty();

    [Fact] void should_complete_the_step_at_the_retried_event() => _completedAt.ShouldEqual((EventSequenceNumber?)_failedAt);
}
