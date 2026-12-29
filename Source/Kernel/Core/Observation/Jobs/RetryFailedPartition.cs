// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a job for retrying a failed partition.
/// </summary>
/// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="storage">The <see cref="IStorage"/> used to confirm there is nothing left to handle before clearing a failure.</param>
/// <param name="logger">The logger.</param>
public class RetryFailedPartition(
    JsonSerializerOptions jsonSerializerOptions,
    IStorage storage,
    ILogger<RetryFailedPartition> logger) : Job<RetryFailedPartitionRequest, JobStateWithLastHandledEvent>, IRetryFailedPartition
{
    /// <inheritdoc/>
    /// <remarks>
    /// A retry that fails leaves the partition failed, and the failed partition records the attempt - the job adds
    /// nothing to it. Retained, one job and its failed step accumulated for every attempt made while the client was
    /// away, which is every few minutes per failed partition: thousands within the retention period, each of them
    /// read back by anything listing jobs.
    /// </remarks>
    protected override bool KeepAfterCompletedWithFailures => false;

    /// <inheritdoc/>
    protected override Task OnFailedToPrepare()
    {
        JobFailures.FailedToPrepare(ServiceProvider, "retry_failed_partition");
        return base.OnFailedToPrepare();
    }

    /// <inheritdoc/>
    protected override async Task OnAllStepsCompleted()
    {
        JobFailures.Completed(ServiceProvider, "retry_failed_partition", State.Progress);
        using var scope = logger.BeginJobScope(JobId, JobKey);
        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        if (Request.EpisodeId is not null && !await observer.CanResumeFailedPartition(Request.Key, Request.EpisodeId, Request.DeferralId)) return;

        if (!State.LastHandledEventSequenceNumber.IsActualValue)
        {
            logger.NoEventsWereHandled(nameof(RetryFailedPartition));

            if (!State.SucceededWithoutHandlingAnyEvents)
            {
                // The step ran but the subscriber failed every event — the partition is still
                // legitimately failed. Do not clear it; the next scheduled retry will try again.
                return;
            }

            // The step succeeded having read only events the observer's filters exclude: there is nothing for the
            // subscriber to handle up to there, so the failure is resolved without claiming any event was handled.
            // Whether anything arrived for the partition after what the step read is decided by the observer once the
            // failure is cleared - checking here would race with appends live delivery skips while it is failed.
            if (State.LastScannedEventSequenceNumber.IsActualValue)
            {
                logger.ClearingFailedPartitionWithOnlyExcludedEvents(Request.Key, State.LastScannedEventSequenceNumber);
                await observer.FailedPartitionRecovered(Request.Key, EventSequenceNumber.Unavailable, State.LastScannedEventSequenceNumber, Request.EpisodeId, Request.DeferralId, Request.FromSequenceNumber, Request.RecoveryToken);
                return;
            }

            // The step succeeded having read nothing. Clearing the failure here advances the observer past
            // the failed event without the handler ever running, so it is only correct when there genuinely
            // is no event left to handle — otherwise recovery silently discards the missed side effect and
            // reports the observer healthy. Confirm it against the event sequence before clearing. The retry
            // reminder was removed when this recovery started, so a partition kept failed gets another one.
            // The tail is read first: an event stored after that is then either found by the check, or found by the observer
            // once the failure is cleared. Read last, the tail could cover an event the check did not see.
            var hasReachedStart = await HasSequenceReachedStart();
            if (await HasEventsLeftToHandle())
            {
                logger.NotClearingFailedPartitionWithEventsLeftToHandle(Request.Key, Request.FromSequenceNumber);
                await observer.FailedPartitionNotRecovered(Request.Key, Request.EpisodeId, Request.DeferralId);
                return;
            }

            logger.ClearingFailedPartitionWithNothingLeftToHandle(Request.Key, Request.FromSequenceNumber);

            // A position the sequence has not reached still gets an event, so it is not reported as handled. The observer
            // then looks for events from the start of this retry itself.
            var lastHandled = hasReachedStart ? Request.FromSequenceNumber : EventSequenceNumber.Unavailable;
            await observer.FailedPartitionRecovered(Request.Key, lastHandled, EventSequenceNumber.Unavailable, Request.EpisodeId, Request.DeferralId, Request.FromSequenceNumber, Request.RecoveryToken);
            return;
        }

        if (!State.HandledAllEvents)
        {
            logger.NotAllEventsWereHandled(nameof(RetryFailedPartition), State.LastHandledEventSequenceNumber);
            await observer.FailedPartitionPartiallyRecovered(Request.Key, State.LastHandledEventSequenceNumber, Request.EpisodeId, Request.DeferralId);
            return;
        }

        await observer.FailedPartitionRecovered(Request.Key, State.LastHandledEventSequenceNumber, State.LastScannedEventSequenceNumber, Request.EpisodeId, Request.DeferralId, Request.FromSequenceNumber, Request.RecoveryToken);
    }

    /// <inheritdoc/>
    protected override JobDetails GetJobDetails() => $"{Request.ObserverKey.ObserverId}-{Request.Key}";

    /// <inheritdoc/>
    protected override async Task<bool> CanResume()
    {
        if (State.Request is null)
        {
            return false;
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        if (!await observer.IsSubscribed()) return false;
        var subscription = await observer.GetSubscription();
        return !typeof(IWebhookObserverSubscriber).IsAssignableFrom(subscription.SubscriberType) ||
            await observer.CanResumeFailedPartition(Request.Key, Request.EpisodeId, Request.DeferralId);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A step that timed out is run again - the callee was too busy, which says nothing about the events - and the
    /// partition is reported as failed only when the attempts are used up.
    /// </remarks>
    protected override bool ShouldRetryStep(JobStepId stepId, JobStepResult result, int attempt) =>
        TransientTimeouts.ShouldRetry(result, attempt, jsonSerializerOptions);

    /// <inheritdoc/>
    protected override async Task OnStepCompletedOrStopped(JobStepId jobStepId, JobStepResult result)
    {
        await TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(GrainFactory.GetGrain<IObserver>(Request.ObserverKey), result, jsonSerializerOptions, logger, Request.ReplayEpoch, Request.ReplayUpTo, Request.RecoveryToken);
        State.HandleResult(result, jsonSerializerOptions);
    }

    /// <inheritdoc/>
    protected override Task<IImmutableList<JobStepDetails>> PrepareSteps(RetryFailedPartitionRequest request)
    {
        var steps = new[]
        {
            CreateStep<IHandleEventsForPartition>(
                new HandleEventsForPartitionArguments(
                    request.ObserverKey,
                    request.ObserverType,
                    request.Key,
                    request.FromSequenceNumber,
                    request.ReplayUpTo ?? EventSequenceNumber.Max,
                    ObservationStateFor(request),
                    request.EventTypes)
                {
                    RetriesFailedPartition = true,
                    ReaderScope = request.ReaderScope,
                    EpisodeId = request.EpisodeId,
                    DeferralId = request.DeferralId,
                    ReplayEpoch = request.ReplayEpoch,
                    RecoveryToken = request.RecoveryToken
                })
        }.ToImmutableList();

        return Task.FromResult<IImmutableList<JobStepDetails>>(steps);
    }

    /// <summary>
    /// Gets the state the retried events are delivered in.
    /// </summary>
    /// <param name="request">The <see cref="RetryFailedPartitionRequest"/> being recovered.</param>
    /// <returns>
    /// <see cref="EventObservationState.Replay"/> when the failure happened in a replay that was bounded, otherwise
    /// <see cref="EventObservationState.None"/>.
    /// </returns>
    /// <remarks>
    /// The step reads no further than the replay bound, so every event it delivers belongs to the replay and must
    /// reach the subscriber as one - otherwise a handler excluded from replay runs again, and a receiver that picks
    /// its deduplication receipt from the state treats the redelivery as live. A failure without a bound has no
    /// boundary between replayed and live events, so it stays live rather than label later events as replayed.
    /// </remarks>
    static EventObservationState ObservationStateFor(RetryFailedPartitionRequest request) =>
        request.ReplayEpoch is not null && request.ReplayUpTo is not null
            ? EventObservationState.Replay
            : EventObservationState.None;

    IEventSequenceStorage GetEventSequenceStorage() => storage
        .GetEventStore(Request.ObserverKey.EventStore)
        .GetNamespace(Request.ObserverKey.Namespace)
        .GetEventSequence(Request.ObserverKey.EventSequenceId);

    /// <summary>
    /// Check whether the event sequence has reached the position the retry started from.
    /// </summary>
    /// <returns>True when the position holds, or has held, an event; false when it does not or when that is not known.</returns>
    /// <remarks>
    /// Not knowing is treated as not reached. The failure is then cleared without claiming an event, which can cost a repeated
    /// lookup but cannot move the observer past an event that is stored later.
    /// </remarks>
    async Task<bool> HasSequenceReachedStart()
    {
        try
        {
            var tail = await GetEventSequenceStorage().GetTailSequenceNumber();
            return tail.IsActualValue && tail >= Request.FromSequenceNumber;
        }
        catch (Exception ex)
        {
            logger.FailedReadingTailForRetriedPartition(ex, Request.Key, Request.FromSequenceNumber);
            return false;
        }
    }

    /// <summary>
    /// Check whether the event sequence still holds an event the failed partition has not handled.
    /// </summary>
    /// <returns>True when there is at least one event left to handle, false when there is nothing left.</returns>
    /// <remarks>
    /// The answer decides whether a step that read nothing is evidence of a stale failure record. When the
    /// event sequence cannot be reached the honest answer is "assume there is" — leaving the partition failed
    /// costs another retry, while clearing it loses the work for good.
    /// </remarks>
    async Task<bool> HasEventsLeftToHandle()
    {
        try
        {
            var eventTypes = ObserverReaderScope
                .ForRequest(Request.ReaderScope, Request.EventTypes)
                .EventTypesToRead(Request.EventTypes);
            var nextSequenceNumber = await GetEventSequenceStorage().GetNextSequenceNumberGreaterOrEqualThan(
                Request.FromSequenceNumber,
                eventTypes,
                Request.Key);

            // An event past a replay bound belongs to catch-up, not to this bounded retry.
            return nextSequenceNumber.IsActualValue && nextSequenceNumber <= (Request.ReplayUpTo ?? EventSequenceNumber.Max);
        }
        catch (Exception ex)
        {
            logger.FailedCheckingForEventsLeftToHandle(ex, Request.Key, Request.FromSequenceNumber);
            return true;
        }
    }
}
