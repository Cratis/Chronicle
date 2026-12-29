// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

public partial class HandleEventsForPartition
{
    /// <summary>
    /// Creates the result for a failure the observer could not be told about. It is handed to the job as transient, so
    /// the job runs the step again and reports the partition as failed when the attempts run out - a failure is never
    /// left without a failed partition to retry it.
    /// </summary>
    /// <param name="partition">The partition the step was handling.</param>
    /// <param name="failedAt">The sequence number the partition failed at.</param>
    /// <param name="lastSuccessfullyHandled">The last successfully handled event sequence number.</param>
    /// <param name="error">The failure.</param>
    /// <returns>The <see cref="JobStepResult"/>.</returns>
    static JobStepResult UnreportedFailure(Key partition, EventSequenceNumber failedAt, EventSequenceNumber lastSuccessfullyHandled, Exception error)
    {
        var messages = TransientTimeouts.ShortenForStep(error.GetAllMessages());
        return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
            CreateResult(lastSuccessfullyHandled) with { TransientFailure = new(partition, failedAt, messages) },
            messages,
            string.Empty));
    }

    /// <summary>
    /// Gets the event a retry of the replay must stop at. Only the replay of a single partition can have one. The end of a step in a
    /// whole-observer replay belongs to that replay alone: its retry reads on, and only then may it rebuild the read model of a reducer.
    /// </summary>
    /// <param name="currentState">The state of the step.</param>
    /// <returns>The last event to handle, or null when there is no limit.</returns>
    static EventSequenceNumber? ReplayBound(HandleEventsForPartitionState currentState) =>
        currentState.EndEventSequenceNumber == EventSequenceNumber.Max || IsPartOfWholeReplay(currentState) ? null : currentState.EndEventSequenceNumber;

    /// <summary>
    /// Gets whether the step is one of the steps of a whole-observer replay. A retry of a bounded replay is delivered as a replay
    /// too, but it is not part of one: it must report the bound it was given, or the retry after it would read past the replay.
    /// </summary>
    /// <param name="currentState">The state of the step.</param>
    /// <returns>True if it is.</returns>
    static bool IsPartOfWholeReplay(HandleEventsForPartitionState currentState) =>
        currentState.EventObservationState == EventObservationState.Replay && !currentState.RebuildsReadModel &&
        currentState.RetriesFailedPartition != true;

    Task ReportPartitionDeferred(HandleEventsForPartitionState currentState, PartitionDeferral deferral)
    {
        if (currentState.RecoveryToken is not null || currentState.ReplayJobId is not null)
        {
            return _observer.PartitionDeferred(
                currentState.Partition,
                deferral,
                currentState.EpisodeId,
                currentState.DeferralId,
                new PartitionFailureContext(ReplayEpoch: currentState.ReplayEpoch, ReplayUpTo: ReplayBound(currentState))
                {
                    RecoveryToken = currentState.RecoveryToken,
                    ReplayJobId = currentState.ReplayJobId
                });
        }

        return currentState.ReplayEpoch is { } replayEpoch
            ? _observer.PartitionDeferred(currentState.Partition, deferral, currentState.EpisodeId, currentState.DeferralId, replayEpoch, ReplayBound(currentState))
            : _observer.PartitionDeferred(currentState.Partition, deferral, currentState.EpisodeId, currentState.DeferralId);
    }

    Task ReportPartitionFailed(HandleEventsForPartitionState currentState, EventSequenceNumber failedAt, BatchFailure failure) =>
        ReportPartitionFailed(currentState, failedAt, failure.Messages, failure);

    Task ReportPartitionFailed(HandleEventsForPartitionState currentState, EventSequenceNumber failedAt, IEnumerable<string> messages, BatchFailure failure) =>
        currentState.ReplayEpoch is not null || failure.WebhookGone is not null ||
        currentState.RecoveryToken is not null || currentState.ReplayJobId is not null
            ? _observer.PartitionFailed(
                _eventSourceId,
                failedAt,
                messages,
                failure.StackTrace,
                failure.Kind,
                currentState.EpisodeId,
                currentState.DeferralId,
                new PartitionFailureContext(failure.Policy, null, currentState.ReplayEpoch, currentState.ReplayEpoch is null ? null : ReplayBound(currentState))
                {
                    WebhookGone = failure.WebhookGone,
                    RecoveryToken = currentState.RecoveryToken,
                    ReplayJobId = currentState.ReplayJobId
                })
            : _observer.PartitionFailed(_eventSourceId, failedAt, messages, failure.StackTrace, failure.Kind, currentState.EpisodeId, currentState.DeferralId, failure.Policy);

    async Task<bool> TryReportPartitionFailed(HandleEventsForPartitionState currentState, EventSequenceNumber failedAt, Exception error)
    {
        try
        {
            await ReportPartitionFailed(currentState, failedAt, error.GetAllMessages(), new([], error.StackTrace ?? string.Empty, error.ToFailureKind()));
            return true;
        }
        catch (Exception reportError)
        {
            if (TransientTimeouts.IsTimeout(reportError))
            {
                TransientTimeouts.LogBestEffort(() => logger.PartitionFailedReportTimedOut(failedAt, reportError.GetType().Name));
            }
            else
            {
                logger.FailedReportingPartitionFailed(reportError, _eventSourceId, failedAt);
            }

            return false;
        }
    }

    /// <summary>
    /// Reports progress from the step's background work. The state update and the debounced write run as one
    /// callback on the activation, so a stopped or deactivating step either records the whole batch or none of it.
    /// </summary>
    /// <param name="lastHandled">The last handled event sequence number.</param>
    /// <returns>True when the progress was recorded; false when the step refused the callback because its run is closed.</returns>
    async Task<bool> ReportFromWork(EventSequenceNumber lastHandled)
    {
        await ConfirmBulkWindowDurability();
        var reported = await TryInvokeOnActivation(() => ReportNewSuccessfullyHandledEvent(lastHandled));
        if (reported.TryGetError(out var rejection))
        {
            logger.CheckpointCallbackRejected(_eventSourceId, rejection, lastHandled);
            return false;
        }

        return true;
    }

    Task ReportHandledEvents(Key partition, AppendedEvent[] handledEvents, EventSequenceNumber handledUpTo, CancellationToken cancellationToken) =>
        ReportHandledEvents(
            partition,
            handledEvents.Where(e => e.Context.SequenceNumber <= handledUpTo).CountByEventType(),
            handledUpTo,
            cancellationToken);

    Task ReportHandledEvents(Key partition, IReadOnlyDictionary<EventTypeId, EventCount> counts, EventSequenceNumber handledUpTo, CancellationToken cancellationToken) =>
        TransientTimeouts.ReportHandledEventsWithoutFailing(
            _observer,
            new(partition, counts, JobStepId, handledUpTo),
            TransientRetryDelay,
            logger,
            cancellationToken);
}
