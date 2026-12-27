// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a job for retrying a failed partition.
/// </summary>
/// <param name="replayStateServiceClient"><see cref="IObserverServiceClient"/>.</param>
/// <param name="storage"><see cref="IStorage"/> for reading the persisted projection definition on resume.</param>
/// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="logger">The logger.</param>
public class ReplayObserverPartition(
    IObserverServiceClient replayStateServiceClient,
    IStorage storage,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<ReplayObserverPartition> logger) : Job<ReplayObserverPartitionRequest, JobStateWithLastHandledEvent>, IReplayObserverPartition
{
    bool _releaseScheduled;

    /// <summary>
    /// Gets the retained notification releasing an observer after a partition replay that was refused or failed to start.
    /// </summary>
    internal Task CompletionNotification { get; private set; } = Task.CompletedTask;

    /// <inheritdoc/>
    /// <remarks>
    /// Recovery of a running job can bypass CanResume and go straight to finalization. Check before the base
    /// implementation writes progress or dispatches anything; a scope refusal is terminal, not a resumable stop.
    /// </remarks>
    public new async Task<Result<ResumeJobSuccess, ResumeJobError>> Resume()
    {
        if (State.Request is null)
        {
            return await base.Resume();
        }

        try
        {
            await EnsureReplaySupported();
        }
        catch (GlobalProjectionReplayNotSupported)
        {
            return Result.Failed<ResumeJobSuccess, ResumeJobError>(CannotResumeJobError.JobCannotBeResumed);
        }

        return await base.Resume();
    }

    /// <summary>
    /// Gets what a replay of a partition reports to its observer.
    /// </summary>
    /// <param name="observer">The observer reported to.</param>
    /// <param name="request">The request of the replay.</param>
    /// <param name="state">The recorded state of the replay.</param>
    /// <returns>The handled and scanned positions and the event types the replay proved to have handled.</returns>
    internal static async Task<(EventSequenceNumber Handled, EventSequenceNumber Scanned, EventType[] ReplayedEventTypes)> CoverageToReport(
        IObserver observer,
        ReplayObserverPartitionRequest request,
        JobStateWithLastHandledEvent state)
    {
        // How far it read is only trusted from a replay that completed, so a stopped replay never skips events.
        var lastScanned = state.HandledAllEvents ? state.LastScannedEventSequenceNumber : EventSequenceNumber.Unavailable;

        // A selected-type replay cannot prove that it handled the event which failed for this partition.
        var replayedEventTypes = state.HandledAllEvents && request.ReplaysAllEventTypes ? request.EventTypes.ToArray() : [];
        lastScanned = ScannedBelowHeldBackDeliveryWhenNothingWasRead(request, state.LastHandledEventSequenceNumber, lastScanned, replayedEventTypes);

        var (handled, scanned) = await CoverageHeldBelowLiveDelivery(observer, request, state.LastHandledEventSequenceNumber, lastScanned);
        return (handled, scanned, replayedEventTypes);
    }

    /// <inheritdoc/>
    protected override async Task OnBeforeStartingJobSteps()
    {
        try
        {
            await EnsureReplaySupported();
            if (Request.ObserverType == ObserverType.Projection)
            {
                await ClearAppliedPartition();
            }
            else
            {
                await replayStateServiceClient.BeginReplayPartitionFor(State.ObserverDetails, Request.Key);
            }
        }
        catch
        {
            // The job fails without running a step and will not report back; the failed start is all the observer sees.
            await FailAndReleaseHeldPartition();
            throw;
        }
    }

    /// <inheritdoc/>
    protected override Task OnBeforeResumingJobSteps() => EnsureReplaySupported();

    /// <inheritdoc/>
    protected override async Task OnBeforeDispatchingJobSteps(JobStepDispatchContext context)
    {
        if (Request.ObserverType != ObserverType.Projection || State.ReplayPartitionLedgerCleared)
        {
            return;
        }

        // Older job documents have no flag. Choreography persists Scheduled before dispatching a step;
        // a step that was already dispatched must not have its position reset on resume.
        var steps = await Storage.JobSteps.GetForJob(JobId);
        steps.RethrowError();
        if (steps.AsT0.Any(step => step.Status is JobStepStatus.Scheduled or JobStepStatus.Running or JobStepStatus.CompletedSuccessfully or JobStepStatus.CompletedWithFailure ||
            step.StatusChanges.Any(change => change.Status is JobStepStatus.Scheduled or JobStepStatus.Running)))
        {
            return;
        }

        await ClearAppliedPartition();
    }

    /// <inheritdoc/>
    protected override async Task<bool> CanResume()
    {
        if (State.Request is null)
        {
            return false;
        }

        await EnsureReplaySupported();
        return await base.CanResume();
    }

    /// <inheritdoc/>
    protected override Task OnFailedToPrepare()
    {
        JobFailures.FailedToPrepare(ServiceProvider, "replay_partition");
        return EnsureReplaySupported();
    }

    /// <inheritdoc/>
    protected override async Task OnAllStepsCompleted()
    {
        JobFailures.Completed(ServiceProvider, "replay_partition", State.Progress);
        await EnsureReplaySupported();
        using var scope = logger.BeginJobScope(JobId, JobKey);
        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        if (State is { HandledAllEvents: false, LastHandledEventSequenceNumber.IsActualValue: true })
        {
            logger.NotAllEventsWereHandled(nameof(ReplayObserverPartition), State.LastHandledEventSequenceNumber);
        }

        await replayStateServiceClient.EndReplayPartitionFor(State.ObserverDetails, Request.Key);

        if (!State.LastHandledEventSequenceNumber.IsActualValue)
        {
            logger.NoEventsWereHandled(nameof(ReplayObserverPartition));
        }

        // The observer is always told the replay is over, even when it handled nothing - a replay that read only
        // events the observer's filters exclude still has to stop holding back live delivery for the partition.
        var (handled, scanned, replayedEventTypes) = await CoverageToReport(observer, Request, State);
        await PersistReplayProof();
        await observer.PartitionReplayed(Request, Request.Key, handled, scanned, replayedEventTypes, JobId);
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
        await TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(GrainFactory.GetGrain<IObserver>(Request.ObserverKey), result, jsonSerializerOptions, logger, new ReplayEpoch(JobId.Value), Request.ToSequenceNumber == EventSequenceNumber.Max ? null : Request.ToSequenceNumber, replayJobId: JobId);
        State.HandleResult(result, jsonSerializerOptions);
        var completed = result.TryGetError(out _) ? null : HandleEventsStepResults.ReadProgress(result, jsonSerializerOptions);
        State.AllReadEventsAcknowledged = completed is { AllReadEventsAcknowledged: true, EventTypesRead: not null };
        State.ReadModelReplaced = completed is { ReadModelReplaced: true };
        State.EventTypesRead = completed?.EventTypesRead ?? [];
        State.FiltersApplied = completed?.FiltersApplied;
    }

    /// <inheritdoc/>
    protected override JobDetails GetJobDetails() => $"{Request.ObserverKey.ObserverId}-{Request.Key}";

    /// <inheritdoc/>
    protected override async Task<IImmutableList<JobStepDetails>> PrepareSteps(ReplayObserverPartitionRequest request)
    {
        await EnsureReplaySupported(request);
        return new[]
        {
            CreateStep<IHandleEventsForPartition>(
                new HandleEventsForPartitionArguments(
                    request.ObserverKey,
                    request.ObserverType,
                    request.Key,
                    request.FromSequenceNumber,
                    request.ToSequenceNumber,
                    EventObservationState.Replay,
                    request.EventTypes)
                {
                    ReaderScope = request.ReaderScope,
                    ReplayEpoch = new ReplayEpoch(JobId.Value),
                    OwnershipEpoch = request.OwnershipEpoch,
                    RebuildsReadModel = true
                })
        }.ToImmutableList();
    }

    static EventSequenceNumber FurthestOf(EventSequenceNumber lastHandled, EventSequenceNumber lastScanned)
    {
        if (!lastScanned.IsActualValue)
        {
            return lastHandled;
        }

        return !lastHandled.IsActualValue || lastScanned > lastHandled ? lastScanned : lastHandled;
    }

    /// <summary>
    /// An empty replay that did not prove every event type replayed must catch up from where live delivery was held
    /// back, not from First or from nowhere, so the events held back while it ran are still delivered.
    /// </summary>
    /// <param name="request">The request of the replay.</param>
    /// <param name="lastHandled">The last handled position of the replay.</param>
    /// <param name="lastScanned">The last scanned position the replay can vouch for.</param>
    /// <param name="replayedEventTypes">The event types the replay proved it replayed.</param>
    /// <returns>The scanned position to report.</returns>
    static EventSequenceNumber ScannedBelowHeldBackDeliveryWhenNothingWasRead(ReplayObserverPartitionRequest request, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned, EventType[] replayedEventTypes)
    {
        var readNothing = !FurthestOf(lastHandled, lastScanned).IsActualValue;
        var heldBackAfterFirst = request.HeldBackFrom.IsActualValue && request.HeldBackFrom > EventSequenceNumber.First;
        return readNothing && replayedEventTypes.Length == 0 && heldBackAfterFirst ? request.HeldBackFrom - 1UL : lastScanned;
    }

    static async Task<(EventSequenceNumber Handled, EventSequenceNumber Scanned)> CoverageHeldBelowLiveDelivery(IObserver observer, ReplayObserverPartitionRequest request, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned)
    {
        if (request.ReplaysAllEventTypes)
        {
            return (lastHandled, lastScanned);
        }

        if (!request.HeldBackFrom.IsActualValue)
        {
            return await CoverageForLegacyReplay(observer, request, lastHandled, lastScanned);
        }

        var reach = FurthestOf(lastHandled, lastScanned);
        if (!reach.IsActualValue || reach < request.HeldBackFrom)
        {
            return (lastHandled, lastScanned);
        }

        if (request.HeldBackFrom == EventSequenceNumber.First)
        {
            return (EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
        }

        var below = request.HeldBackFrom - 1UL;
        return (lastHandled.IsActualValue && lastHandled < request.HeldBackFrom ? lastHandled : below, below);
    }

    static async Task<(EventSequenceNumber Handled, EventSequenceNumber Scanned)> CoverageForLegacyReplay(IObserver observer, ReplayObserverPartitionRequest request, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned)
    {
        try
        {
            var observedEventTypes = await observer.GetEventTypes();
            return observedEventTypes.All(observed => request.EventTypes.Any(selected => selected.Id == observed.Id))
                ? (lastHandled, lastScanned)
                : (EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
        }
        catch (Exception)
        {
            // Without a known held-back position or proof of full coverage, catch-up must start at First.
            return (EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
        }
    }

    async Task PersistReplayProof()
    {
        if (!State.AllReadEventsAcknowledged || !Request.ReplaysAllEventTypes) return;
        if (Request.FromSequenceNumber != EventSequenceNumber.First || Request.ToSequenceNumber != EventSequenceNumber.Max) return;

        // Persist the step's proof before reporting. If the write fails, the replay still ends but the observer keeps
        // the failure without stored proof.
        await WriteState();
    }

    async Task ClearAppliedPartition()
    {
        await replayStateServiceClient.BeginReplayPartitionFor(State.ObserverDetails, Request.Key);
        State.ReplayPartitionLedgerCleared = true;
        try
        {
            await WriteStateAsync();
        }
        catch
        {
            State.ReplayPartitionLedgerCleared = false;
            throw;
        }
    }

    async Task EnsureReplaySupported(ReplayObserverPartitionRequest? request = null)
    {
        request ??= Request;
        try
        {
            await GlobalProjectionReplay.EnsureSupported(storage, request.ObserverKey, request.ObserverType, State, WriteStateAsync);
        }
        catch (GlobalProjectionReplayNotSupported)
        {
            ScheduleReleaseOfHeldPartition(request);
            throw;
        }
    }

    /// <summary>
    /// Releases the partition once it is durable that this job will never replay it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// While the stored job still says it is starting, recovery can resume it and it keeps the partition. Releasing then
    /// would let the replay clear the ledger under live delivery. The job framework records the reason for the failure.
    /// </remarks>
    async Task FailAndReleaseHeldPartition()
    {
        if (_releaseScheduled)
        {
            return;
        }

        var status = State.Status;
        State.Status = JobStatus.Failed;
        if ((await WriteState()).TryGetException(out _))
        {
            State.Status = status;
            return;
        }

        ScheduleReleaseOfHeldPartition(Request);
    }

    void ScheduleReleaseOfHeldPartition(ReplayObserverPartitionRequest request)
    {
        if (_releaseScheduled)
        {
            return;
        }

        _releaseScheduled = true;

        // Release the held partition without advancing its watermark or resolving its failures.
        // Retain rather than await: the observer can still be waiting for this job's Start turn.
        CompletionNotification = ReleaseHeldPartition(request);
    }

    async Task ReleaseHeldPartition(ReplayObserverPartitionRequest request) => await GrainFactory.GetGrain<IObserver>(request.ObserverKey)
        .ReleaseRefusedPartitionReplay(request, request.Key, request.HeldBackFrom);
}
