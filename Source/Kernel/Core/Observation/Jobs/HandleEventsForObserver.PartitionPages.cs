// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Partial for walking the event sequence once for an observer that takes pages spanning partitions, and settling each partition on its own.
/// </content>
public partial class HandleEventsForObserver
{
    async Task<(JobStepResult? Result, EventSequenceNumber LastSuccessfullyHandledEventSequenceNumber)> HandlePartitionPage(
        HandleEventsForObserverState currentState,
        AppendedEvent[] events,
        TimeSpan subscriberTimeout,
        HashSet<Key> failedPartitions,
        EventSequenceNumber lastSuccessfullyHandledEventSequenceNumber,
        CancellationToken cancellationToken)
    {
        var batches = events
            .GroupBy(_ => _.Context.EventSourceId)
            .Select(group => new ObserverPartitionBatch(group.Key, [.. group.OrderBy(_ => _.Context.SequenceNumber)]))
            .ToList();
        if (batches.Count == 0)
        {
            return (null, lastSuccessfullyHandledEventSequenceNumber);
        }

        logger.DeliveringPage(events.Length, batches.Count);
        var dispatched = false;
        var delivery = await TryHandlePartitionPage(batches, subscriberTimeout, () => dispatched = true);
        if (delivery.TryGetException(out var exception))
        {
            return (await HandlePageDispatchException(events[0], exception), lastSuccessfullyHandledEventSequenceNumber);
        }

        if (!delivery.TryGetResult(out var page))
        {
            return (null, lastSuccessfullyHandledEventSequenceNumber);
        }

        if (!dispatched)
        {
            return (null, lastSuccessfullyHandledEventSequenceNumber);
        }

        // Partitions that failed or were disconnected settle first, in the order of the event they stopped at. A partition only
        // handled events before the one it stopped at, so each one is recorded before the checkpoint moves past that event.
        // The ones that succeeded settle afterwards, in sequence order.
        var settled = page.Batches
            .Select(batch => (Batch: batch, Result: page.Result.Results.TryGetValue(batch.Partition, out var result)
                ? result
                : ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The subscriber did not answer for the partition")))
            .Select(_ => (_.Batch, _.Result, LastHandled: _.Result.State is ObserverSubscriberState.Failed
                ? FailedDelivery.LastHandled(_.Result.LastSuccessfulObservation, [.. _.Batch.Events])
                : _.Result.LastSuccessfulObservation))
            .OrderBy(_ => _.Result.State == ObserverSubscriberState.Ok ? 1 : 0)
            .ThenBy(_ => GetSettlingPosition(_.Result, _.LastHandled, [.. _.Batch.Events]))
            .ToList();
        var highestHandled = settled
            .Where(_ => (_.Result.State is ObserverSubscriberState.Ok or ObserverSubscriberState.Failed) && _.LastHandled.IsActualValue)
            .Select(_ => _.LastHandled.Value)
            .DefaultIfEmpty(0UL)
            .Max();
        var disconnected = false;

        foreach (var (batch, result, _) in settled)
        {
            var handledEvents = batch.Events.ToArray();
            if (result.State is ObserverSubscriberState.Failed)
            {
                var (failedResult, last) = await HandleFailedSubscriberResult(
                    currentState,
                    batch.Partition,
                    result,
                    handledEvents,
                    lastSuccessfullyHandledEventSequenceNumber,
                    cancellationToken);
                lastSuccessfullyHandledEventSequenceNumber = last;

                // The partition is parked and its recovery belongs to the retry job, so the others in the page carry on.
                if (_stepClosed)
                {
                    return (failedResult, lastSuccessfullyHandledEventSequenceNumber);
                }

                failedPartitions.Add(batch.Partition);
                _partitionFailedInSweep = true;
                continue;
            }

            // The step ends when a partition is disconnected, and what the page did not record is delivered again from the checkpoint.
            // Further disconnected partitions are recorded only when the checkpoint moves past their first event.
            var isDisconnected = result.State is ObserverSubscriberState.Disconnected;
            if (isDisconnected && disconnected && handledEvents[0].Context.SequenceNumber.Value > highestHandled)
            {
                continue;
            }

            var (stepResult, newLast) = await HandleSubscriberResult(currentState, batch.Partition, result, handledEvents, lastSuccessfullyHandledEventSequenceNumber, cancellationToken);
            lastSuccessfullyHandledEventSequenceNumber = newLast;
            if (isDisconnected && !_stepClosed)
            {
                disconnected = true;
                continue;
            }

            if (stepResult is not null)
            {
                return (stepResult, lastSuccessfullyHandledEventSequenceNumber);
            }
        }

        return disconnected
            ? (await EndDisconnectedPage(), lastSuccessfullyHandledEventSequenceNumber)
            : (null, lastSuccessfullyHandledEventSequenceNumber);
    }

    static ulong GetSettlingPosition(ObserverSubscriberResult result, EventSequenceNumber lastHandled, AppendedEvent[] events) => result.State switch
    {
        ObserverSubscriberState.Failed when result.FailedAt.IsActualValue && result.FailedPartition is not null => result.FailedAt.Value,
        ObserverSubscriberState.Failed => FailedDelivery.Position(lastHandled, events).Value,
        ObserverSubscriberState.Disconnected => events[0].Context.SequenceNumber.Value,
        _ => lastHandled.IsActualValue ? lastHandled.Value : ulong.MaxValue
    };

    async Task<JobStepResult> EndDisconnectedPage()
    {
        if (!await FlushReplayReports()) return ClosedResult();
        if (!Advanced(await FlushFromWork())) return ClosedResult();

        return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(CreateResult(_lastDurableCheckpoint), [SubscriberDisconnected], string.Empty));
    }

    async Task<Catch<(ObserverPageResult Result, ObserverPartitionBatch[] Batches), OneOf.Types.None>> TryHandlePartitionPage(
        List<ObserverPartitionBatch> batches,
        TimeSpan subscriberTimeout,
        Action onDispatch)
    {
        try
        {
            var decrypted = new List<ObserverPartitionBatch>();
            foreach (var batch in batches)
            {
                decrypted.Add(batch with { Events = await DecryptEvents(batch.Events) });
            }

            var target = subscriberSelector.Select(_subscription, batches[0].Partition);
            var subscriber = (IObserverPartitionPageSubscriber)grainFactory.GetGrain(_subscription.SubscriberType, _subscription.GetSubscriberKeyFor(ObserverSubscriberKey.AllPartitions, target.SiloAddress));
            var subscriberContext = new ObserverSubscriberContext(target.ConnectedClient ?? _subscription.Arguments) { Origin = _origin }
                .WithDeadlines(subscriberTimeout, _abandonedDeliveryHold, _clock);
            _deliveryFence = AbandonedDeliveryDrain.Capture(_subscription, ObserverSubscriberKey.AllPartitions, target, subscriberContext);
            onDispatch();
            var result = await subscriber.OnNextPartitionsWithin(subscriberTimeout, decrypted, subscriberContext, _subscriberCallMeasurement);
            return (result, decrypted.ToArray());
        }
        catch (Exception ex)
        {
            logger.ErrorHandling(ex, ObserverSubscriberKey.AllPartitions);
            return ex;
        }
    }
}
