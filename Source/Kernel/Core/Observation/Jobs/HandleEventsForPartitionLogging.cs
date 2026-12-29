// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class HandleEventsForPartitionLogging
{
    [LoggerMessage(LogLevel.Warning, "Failing job {JobId} step {JobStepId}: the prepared job step state was missing its observer key")]
    internal static partial void MissingObserverKey(this ILogger<HandleEventsForPartition> logger, JobId jobId, JobStepId jobStepId);

    [LoggerMessage(LogLevel.Debug, "Preparing HandleEventsForPartition job step handling events for partition {Partition} from sequence number {FromSequenceNumber} to sequence number {ToSequenceNumber}")]
    internal static partial void Preparing(this ILogger<HandleEventsForPartition> logger, Key partition, EventSequenceNumber fromSequenceNumber, EventSequenceNumber toSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Preparing of HandleEventsForPartition job step for partition {Partition} stopped due to the observer subscriber being disconnected")]
    internal static partial void PreparingStoppedUnsubscribed(this ILogger<HandleEventsForPartition> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForPartition job step for partition {Partition} successfully prepared")]
    internal static partial void SuccessfullyPrepared(this ILogger<HandleEventsForPartition> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "Performing HandleEventsForPartition job step for partition {Partition} stopped due to the observer subscriber being disconnected")]
    internal static partial void PerformingStoppedUnsubscribed(this ILogger<HandleEventsForPartition> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForPartition job step started handling events for partition {Partition} from sequence number {FromSequenceNumber} to sequence number {ToSequenceNumber}")]
    internal static partial void StartHandling(this ILogger<HandleEventsForPartition> logger, Key partition, EventSequenceNumber fromSequenceNumber, EventSequenceNumber toSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForPartition job step for partition {Partition} has no more events to handle between sequence number {FromSequenceNumber} and sequence number {ToSequenceNumber}")]
    internal static partial void NoMoreEventsToHandle(this ILogger<HandleEventsForPartition> logger, Key partition, EventSequenceNumber fromSequenceNumber, EventSequenceNumber toSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step for partition {Partition} successfully handled {EventCount} events, but failed handling event at event sequence number {FailedEventSequenceNumber}. Last successfully handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void FailedHandlingEvents(this ILogger<HandleEventsForPartition> logger, Key partition, EventCount eventCount, EventSequenceNumber failedEventSequenceNumber, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "The subscriber answered with an unknown state {State} for partition {Partition}")]
    internal static partial void SubscriberAnsweredWithUnknownState(this ILogger<HandleEventsForPartition> logger, Key partition, ObserverSubscriberState state);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step for partition {Partition} failed handling events due to disconnection. Last successfully handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void EventHandlerDisconnected(this ILogger<HandleEventsForPartition> logger, Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "HandleEventsForPartition job step for partition {Partition} completed successfully all events. Last successfully handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void HandledAllEvents(this ILogger<HandleEventsForPartition> logger, Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step for partition {Partition} completed handling no events")]
    internal static partial void HandledNoEvents(this ILogger<HandleEventsForPartition> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "An error occurred for HandleEventsForPartition job step for partition {Partition}")]
    internal static partial void ErrorHandling(this ILogger<HandleEventsForPartition> logger, Exception error, Key partition);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step for partition {Partition} was cancelled before handling any events")]
    internal static partial void CancelledBeforeHandlingAnyEvents(this ILogger<HandleEventsForPartition> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step for partition {Partition} was cancelled and the last handled event sequence number is {LastHandledEventSequenceNumber}")]
    internal static partial void CancelledAfterHandlingEvents(this ILogger<HandleEventsForPartition> logger, Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step failed to persist state about successfully handling event with sequence number {LastHandledEventSequenceNumber}")]
    internal static partial void FailedToPersistSuccessfullyHandledEvent(this ILogger<HandleEventsForPartition> logger, Exception error, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step failed, but it had successfully handled some events. Last successfully handled event was: {LastHandledEventSequenceNumber}")]
    internal static partial void FailedWithPartialSuccess(this ILogger<HandleEventsForPartition> logger, Exception error, EventSequenceNumber lastHandledEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step for partition {Partition} stopped checkpointing because its run no longer admits callbacks ({Reason}). Progress to event sequence number {EventSequenceNumber} was not recorded; the next run resumes from the last persisted checkpoint")]
    internal static partial void CheckpointCallbackRejected(this ILogger<HandleEventsForPartition> logger, Key partition, ActivationCallbackRejected reason, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step could not report partition {Partition} as failed at event sequence number {FailedAt}; the job runs the step again and reports it when the attempts run out")]
    internal static partial void FailedReportingPartitionFailed(this ILogger<HandleEventsForPartition> logger, Exception error, Key partition, EventSequenceNumber failedAt);

    [LoggerMessage(LogLevel.Warning, "HandleEventsForPartition job step could not report a partition as failed at event sequence number {FailedAt} because the observer did not answer in time; the job runs the step again and reports it when the attempts run out ({ExceptionType})")]
    internal static partial void PartitionFailedReportTimedOut(this ILogger<HandleEventsForPartition> logger, EventSequenceNumber failedAt, string exceptionType);

    [LoggerMessage(LogLevel.Warning, "The read model of partition {Partition} was not corrected by the replay, because {Reason}. Replay the whole observer to correct it")]
    internal static partial void ReadModelNotCorrected(this ILogger<HandleEventsForPartition> logger, Key partition, string reason);

    [LoggerMessage(LogLevel.Warning, "The read model of partition {Partition} was removed, but its watchers could not be told")]
    internal static partial void FailedNotifyingRemovedReadModel(this ILogger<HandleEventsForPartition> logger, Exception error, Key partition);

    [LoggerMessage(LogLevel.Warning, "The observer did not answer with its current subscription. Partition {Partition} is still delivered to the address the step already has")]
    internal static partial void KeepingAddressOfCollapsingProjection(this ILogger<HandleEventsForPartition> logger, Exception error, Key partition);

    [LoggerMessage(LogLevel.Warning, "Could not build a projection to read the retry position; delivering without a known position ({ExceptionType})")]
    internal static partial void RetryPositionProjectionUnavailable(this ILogger<HandleEventsForPartition> logger, string exceptionType);
}
