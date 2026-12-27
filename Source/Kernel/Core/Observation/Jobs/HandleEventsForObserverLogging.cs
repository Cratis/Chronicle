// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class HandleEventsForObserverLogging
{
    [LoggerMessage(LogLevel.Warning, "Failing job {JobId} step {JobStepId}: the prepared job step state was missing its observer key")]
    internal static partial void MissingObserverKey(this ILogger<HandleEventsForObserver> logger, JobId jobId, JobStepId jobStepId);

    [LoggerMessage(LogLevel.Information, "Catch-up sweep for {ObserverKey}, job {JobId} step {JobStepId} activation {ActivationId}, reading range {From}-{To}")]
    internal static partial void CatchUpReadingRange(this ILogger<HandleEventsForObserver> logger, ObserverKey observerKey, JobId jobId, JobStepId jobStepId, ActivationId? activationId, EventSequenceNumber from, EventSequenceNumber to);

    [LoggerMessage(LogLevel.Information, "Catch-up sweep for {ObserverKey}, job {JobId} step {JobStepId} activation {ActivationId}, read sequences {Sequences}")]
    internal static partial void CatchUpReadBatch(this ILogger<HandleEventsForObserver> logger, ObserverKey observerKey, JobId jobId, JobStepId jobStepId, ActivationId? activationId, string sequences);

    [LoggerMessage(LogLevel.Information, "Catch-up sweep for {ObserverKey}, job {JobId} step {JobStepId} activation {ActivationId}, partition batch {Sequences} returned {State} with last acknowledged sequence {LastAcknowledged}")]
    internal static partial void CatchUpPartitionAcknowledged(this ILogger<HandleEventsForObserver> logger, ObserverKey observerKey, JobId jobId, JobStepId jobStepId, ActivationId? activationId, string sequences, ObserverSubscriberState state, EventSequenceNumber lastAcknowledged);

    [LoggerMessage(LogLevel.Information, "Catch-up sweep for {ObserverKey}, job {JobId} step {JobStepId} activation {ActivationId}, saved checkpoint {Previous} -> {Current}")]
    internal static partial void CatchUpCheckpointSaved(this ILogger<HandleEventsForObserver> logger, ObserverKey observerKey, JobId jobId, JobStepId jobStepId, ActivationId? activationId, EventSequenceNumber previous, EventSequenceNumber current);

    [LoggerMessage(LogLevel.Debug, "Delivering a page of {EventCount} events across {PartitionCount} partitions")]
    internal static partial void DeliveringPage(this ILogger<HandleEventsForObserver> logger, int eventCount, int partitionCount);

    [LoggerMessage(LogLevel.Debug, "Preparing HandleEventsForObserver job step handling events from sequence number {FromSequenceNumber} to sequence number {ToSequenceNumber}")]
    internal static partial void Preparing(this ILogger<HandleEventsForObserver> logger, EventSequenceNumber fromSequenceNumber, EventSequenceNumber toSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Preparing of HandleEventsForObserver job step stopped due to the observer subscriber being disconnected")]
    internal static partial void PreparingStoppedUnsubscribed(this ILogger<HandleEventsForObserver> logger);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForObserver job step successfully prepared")]
    internal static partial void SuccessfullyPrepared(this ILogger<HandleEventsForObserver> logger);

    [LoggerMessage(LogLevel.Warning, "Performing HandleEventsForObserver job step stopped due to the observer subscriber being disconnected")]
    internal static partial void PerformingStoppedUnsubscribed(this ILogger<HandleEventsForObserver> logger);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step successfully handled {EventCount} events for partition {Partition}, but failed handling event at event sequence number {FailedEventSequenceNumber}. Last successfully handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void FailedHandlingEvents(this ILogger<HandleEventsForObserver> logger, Key partition, EventCount eventCount, EventSequenceNumber failedEventSequenceNumber, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "The observer has no recovery of partition {Partition} that starts at or before event sequence number {Position}. The step stops in front of that event. Check the failed partition and where its recovery starts, and correct the subscriber or the recovery. Then replay the partition if the observer can be replayed")]
    internal static partial void RecoveryNotRecorded(this ILogger<HandleEventsForObserver> logger, Key partition, EventSequenceNumber position);

    [LoggerMessage(LogLevel.Warning, "The subscriber answered with an unknown state {State} for partition {Partition}")]
    internal static partial void SubscriberAnsweredWithUnknownState(this ILogger<HandleEventsForObserver> logger, Key partition, ObserverSubscriberState state);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step failed handling events for partition {Partition} due to disconnection. Last successfully handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void EventHandlerDisconnected(this ILogger<HandleEventsForObserver> logger, Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForObserver job step completed successfully all events. Last successfully handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void HandledAllEvents(this ILogger<HandleEventsForObserver> logger, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step completed handling no events")]
    internal static partial void HandledNoEvents(this ILogger<HandleEventsForObserver> logger);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForObserver job step skipped partition {Partition} because it is already recorded as failed and is owned by its retry job")]
    internal static partial void SkippingFailedPartition(this ILogger<HandleEventsForObserver> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "An error occurred for HandleEventsForObserver job step for partition {Partition}")]
    internal static partial void ErrorHandling(this ILogger<HandleEventsForObserver> logger, Exception error, Key partition);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step was cancelled before handling any events")]
    internal static partial void CancelledBeforeHandlingAnyEvents(this ILogger<HandleEventsForObserver> logger);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step was cancelled and the last handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void CancelledAfterHandlingEvents(this ILogger<HandleEventsForObserver> logger, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step failed to persist state about successfully handling event with sequence number {LastHandledEventSequenceNumber}")]
    internal static partial void FailedToPersistSuccessfullyHandledEvent(this ILogger<HandleEventsForObserver> logger, Exception error, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step failed, but it had successfully handled some events. Last successfully handled event was: {LastHandledEventSequenceNumber}")]
    internal static partial void FailedWithPartialSuccess(this ILogger<HandleEventsForObserver> logger, Exception error, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForObserver job step stopped checkpointing because its run no longer admits callbacks ({Reason}). The last durable event sequence number is {LastDurableEventSequenceNumber}; the next run resumes from it")]
    internal static partial void CheckpointCallbackRejected(this ILogger<HandleEventsForObserver> logger, ActivationCallbackRejected reason, EventSequenceNumber lastDurableEventSequenceNumber);
}
