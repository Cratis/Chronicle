// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a job for replaying an observer.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ReplayObserver"/> class.
/// </remarks>
/// <param name="replayStateServiceClient"><see cref="IObserverServiceClient"/>.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
/// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="logger">The logger.</param>
/// <param name="jobGauges">The <see cref="IObserverJobGauges"/> the job reports its progress to.</param>
/// <param name="clusterReleases">The releases the cluster runs, deciding whether the steps can end at a fixed event.</param>
public partial class ReplayObserver(
    IObserverServiceClient replayStateServiceClient,
    IStorage storage,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<ReplayObserver> logger,
    IObserverJobGauges? jobGauges = null,
    IClusterReleases? clusterReleases = null) : Job<ReplayObserverRequest, JobStateWithLastHandledEvent>, IReplayObserver
{
    /// <summary>
    /// The number of times the observer is notified that the replay concluded before it is left to the observer's watchdog.
    /// </summary>
    internal const int MaximumNotificationAttempts = 5;

    /// <summary>
    /// The number of times a cancelled replay is ended on every silo before the observer is left replaying for its watchdog.
    /// </summary>
    internal const int MaximumTeardownAttempts = 5;

    /// <summary>
    /// The number of partition steps a replay keeps active at once.
    /// </summary>
    /// <remarks>
    /// Every step reports its progress to the one observer grain, which answers one call at a time. A step per
    /// partition started all at once - thousands of them - queued those calls past the response timeout, and every
    /// timeout made another. The window is what that one grain can serve, not what the silos could run.
    /// </remarks>
    internal const int ActiveStepWindow = 16;

    readonly ObserverJobGaugeReporter _gauge = new(jobGauges, ObserverJobGaugeType.Replay);
    bool _refusalNotificationScheduled;

    /// <summary>
    /// Gets the notification of the observer that the replay concluded, once the job has concluded.
    /// </summary>
    /// <remarks>
    /// It is not awaited from the job's own turn - the observer's replay may still be waiting on this job - so it is
    /// kept here to be observed instead of being dropped. It retries, and a notification that still cannot be delivered
    /// is left for the observer's watchdog, which finds a replaying observer with no replay job and routes it again.
    /// </remarks>
    internal Task CompletionNotification { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets or sets how long to wait before notifying the observer again after it did not take the notification, or
    /// before ending a cancelled replay again after a silo could not end it.
    /// </summary>
    internal TimeSpan NotificationRetryDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <inheritdoc/>
    protected override int? MaxActiveSteps => ActiveStepWindow;

    /// <inheritdoc/>
    /// <remarks>
    /// A definition change replays through Subscribe, and behind Subscribe sits the client's registration call with
    /// a response timeout on it. A reactor or reducer replays with a step per event source, so bringing those steps
    /// up must not be billed to that call.
    /// </remarks>
    protected override bool StartStepsInBackground => true;

    /// <summary>
    /// Gets a value indicating whether an abandoned replay releases the observer at its retained cursor.
    /// </summary>
    /// <remarks>
    /// An abandoned replay keeps the read model as it was before the replay, so the observer must continue from where
    /// that read model is, not from where the replay got to.
    /// </remarks>
    bool ReleasesAbandonedReplayAtRetainedCursor => Request.ObserverType != ObserverType.Reactor;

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
        catch (ReplayNotSupported)
        {
            return Result.Failed<ResumeJobSuccess, ResumeJobError>(CannotResumeJobError.JobCannotBeResumed);
        }

        return await base.Resume();
    }

    /// <inheritdoc/>
    public override Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        _gauge.Release();
        return base.OnDeactivateAsync(reason, cancellationToken);
    }

    /// <inheritdoc/>
    protected override async Task<IImmutableList<JobStepDetails>> PrepareSteps(ReplayObserverRequest request)
    {
        await EnsureReplaySupported(request);
        var observer = GrainFactory.GetGrain<IObserver>(request.ObserverKey);
        State.ReplayStartedAt = DateTimeOffset.UtcNow;
        State.FailedPartitionKeys = (await observer.GetFailedPartitionKeys()).Distinct().ToList();
        State.ReplayPartitionSteps.Clear();

        // An observer that takes pages spanning partitions is replayed in one walk, like a projection, so its pages are filled.
        // So is every observer of a rehearsal or branch: the index of its keys only covers its own events, not the ones it
        // reads from its origin's event log.
        State.ReplayedInOneSweep = request.ObserverType == ObserverType.Projection ||
            Concepts.Branches.BranchScope.IsScoped(request.ObserverKey.Namespace) ||
            (await observer.GetSubscription()).DeliversPartitionPages;
        if (State.ReplayedInOneSweep)
        {
            return
            [
                CreateStep<IHandleEventsForObserver>(
                    new HandleEventsForObserverArguments(
                        request.ObserverKey,
                        request.ObserverType,
                        EventSequenceNumber.First,
                        EventSequenceNumber.Max,
                        EventObservationState.Replay,
                        request.EventTypes)
                    {
                        ReaderScope = request.ReaderScope
                    })
            ];
        }

        var eventStoreStorage = storage.GetEventStore(JobKey.Scope);
        var namespaceStorage = eventStoreStorage.GetNamespace(JobKey.Namespace);
        var observerKeyIndexes = namespaceStorage.ObserverKeyIndexes;

        // Legacy key enumeration used the stored definition at preparation time, not the request's types.
        var readerScope = request.ReaderScope ?? ObserverReaderScope.For(
            false,
            (await eventStoreStorage.Observers.Get(request.ObserverKey.ObserverId)).EventTypes);
        var index = await observerKeyIndexes.GetFor(request.ObserverKey, readerScope);

        // The steps finish at different times, and the furthest event any of them handled moves the observer. They all end at the same
        // event, read before the event sources are listed, and the catch-up that follows the replay handles what was appended later (#7340).
        // A silo of an earlier release would take that end for a limit of the retry, so while there is one the steps have no end.
        var end = EventSequenceNumber.Max;
        if (WholeReplayEndFloor.IsReached(clusterReleases))
        {
            end = await namespaceStorage.GetEventSequence(request.ObserverKey.EventSequenceId).GetTailSequenceNumber();
            if (!end.IsActualValue) return [];
        }

        var keys = index.GetKeys(EventSequenceNumber.First);
        var steps = new List<JobStepDetails>();
        var failedKeys = State.FailedPartitionKeys.ToHashSet();

        await foreach (var key in keys)
        {
            var step = CreateStep<IHandleEventsForPartition>(
                new HandleEventsForPartitionArguments(
                    request.ObserverKey,
                    request.ObserverType,
                    key,
                    EventSequenceNumber.First,
                    end,
                    EventObservationState.Replay,
                    request.EventTypes)
                {
                    ReaderScope = request.ReaderScope,
                    ReplayEpoch = new ReplayEpoch(JobId.Value)
                });
            steps.Add(step);
            if (failedKeys.Contains(key))
            {
                // Only failures present at preparation need coverage tracked in the job state.
                // A step without a recorded successful result (including after a restart before its
                // completion is stored) has no proven watermark and leaves its failure in place.
                State.ReplayPartitionSteps.Add(new(step.Id, key, EventSequenceNumber.Unavailable));
            }
        }

        return steps.ToImmutableList();
    }

    /// <inheritdoc/>
    protected override async Task OnBeforeStartingJobSteps()
    {
        await EnsureNotReplaced();
        await EnsureReplaySupported();
        await DeleteAllOtherJobsForObserver();
        await replayStateServiceClient.BeginReplayFor(State.ObserverDetails with { ReplayJobId = JobId.Value });
        _gauge.Report(JobId, Request.ObserverKey, State.Progress);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A quarantined or disconnected observer cannot enter replay, so resuming beside it would fail only after the job is
    /// recorded as running, leaving it running with no steps for the observer to adopt and wait on forever. Refusing here
    /// keeps the job stopped; the observer resumes it from its own replay entry once it can replay again. Only the
    /// interleaving state query is used - asking the observer to replay from here would wait on it while it may be
    /// resuming this job.
    /// </remarks>
    protected override async Task<bool> CanResume()
    {
        // A job without a request was never persisted, or has been removed since it was found; there is nothing to resume.
        if (State.Request is null)
        {
            return false;
        }

        await EnsureReplaySupported();
        try
        {
            if (!await CheckRecovery())
            {
                return false;
            }
        }
        catch (Exception exception) when (exception is GenerationInitializationReplayNotSupported or ReplayResumeHeld)
        {
            WarnReplayHeld(exception);
            return false;
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        if (!await observer.IsSubscribed())
        {
            return false;
        }

        var observerState = await observer.GetState();
        return observerState.RunningState is not (ObserverRunningState.Quarantined or ObserverRunningState.Disconnected);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>
    /// The sinks pick their container from replay mode alone, so they must not be switched into replay while the observer
    /// may still be handling live events, or a live write lands in the replay container.
    /// </para>
    /// <para>
    /// The observer resumes a stopped replay job from inside its own Replay transition, and has already marked itself
    /// replaying before doing so. Its turn is waiting on this job, so waiting on it from here would hold both until the
    /// call timed out; the interleaving state query tells that case apart and it is not waited on. Any other resume - an
    /// operator's, or one beside an observer whose replay entry was interrupted - waits for the observer to enter replay
    /// and adopt this job before the sinks are switched and the steps start. That cannot deadlock: the observer then finds
    /// this job already running and does not call back into it. If the observer does not enter replay with this job, the
    /// resume fails rather than run steps beside live handling. <see cref="CanResume"/> already refuses an observer that
    /// cannot replay, so this is left for an observer that changed state in between; the job framework then holds
    /// window fills and due step retries while the resume is owed. The job's watchdog retries the hook with a growing
    /// delay until it succeeds (Cratis/Chronicle#5401).
    /// </para>
    /// </remarks>
    /// <exception cref="ObserverDidNotEnterReplay">The observer did not enter replay with this job.</exception>
    /// <exception cref="ReplayResumeHeld">The replay is held because its context cannot be verified.</exception>
    /// <exception cref="InterruptedReplayMustStartAgain">The replay was failed so it can start again with a new job.</exception>
    protected override async Task OnBeforeResumingJobSteps()
    {
        await EnsureReplaySupported();
        try
        {
            if (!await CheckRecovery())
            {
                throw new InterruptedReplayMustStartAgain(JobId);
            }
        }
        catch (Exception exception) when (exception is GenerationInitializationReplayNotSupported or ReplayResumeHeld)
        {
            WarnReplayHeld(exception);
            throw;
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        var observerState = await observer.GetState();
        if (observerState.RunningState != ObserverRunningState.Replaying)
        {
            var replayJobId = await observer.Replay();
            if (replayJobId != JobId)
            {
                throw new ObserverDidNotEnterReplay(Request.ObserverKey, JobId, replayJobId);
            }
        }

        try
        {
            await replayStateServiceClient.ResumeReplayFor(State.ObserverDetails with { ReplayJobId = JobId.Value });
        }
        catch (Exception exception) when (ObserverService.RebuildsReadModel(State.ObserverDetails) && exception is not OperationCanceledException)
        {
            WarnReplayHeld(exception);
            throw;
        }

        _lastHeldWarning = null;
        _gauge.Report(JobId, Request.ObserverKey, State.Progress);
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
        await TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(GrainFactory.GetGrain<IObserver>(Request.ObserverKey), result, jsonSerializerOptions, logger, new ReplayEpoch(JobId.Value), replayJobId: JobId);
        State.HandleResult(result, jsonSerializerOptions);
        var handled = result.TryGetError(out _) ? null : HandleEventsStepResults.ReadProgress(result, jsonSerializerOptions);
        if (handled?.LastHandledEventSequenceNumber.IsActualValue == true)
        {
            for (var index = 0; index < State.ReplayPartitionSteps.Count; index++)
            {
                var step = State.ReplayPartitionSteps[index];
                if (step.Id == jobStepId)
                {
                    State.ReplayPartitionSteps[index] = step with { LastHandledEventSequenceNumber = handled.LastHandledEventSequenceNumber };
                    break;
                }
            }
        }

        var progress = State.Progress;
        _gauge.Update(progress);
        if (progress.TotalSteps > 0)
        {
            var completedSteps = progress.SuccessfulSteps + progress.FailedSteps + progress.StoppedSteps;
            var percentComplete = (double)completedSteps / progress.TotalSteps * 100;
            logger.ReplayProgress(completedSteps, progress.TotalSteps, percentComplete, State.LastHandledEventSequenceNumber);
        }
    }

    /// <inheritdoc/>
    protected override Task OnStopped()
    {
        _gauge.Release();
        return base.OnStopped();
    }

    /// <inheritdoc/>
    protected override async Task OnFailedToPrepare()
    {
        JobFailures.FailedToPrepare(ServiceProvider, "replay");
        await EnsureReplaySupported();
        using var scope = logger.BeginJobScope(JobId, JobKey);
        var quarantine = ReleasesAbandonedReplayAtRetainedCursor;
        try
        {
            await FinalizeOrAbandon(promote: false);
        }
        catch (Exception exception)
        {
            logger.ReplayFinalizationFailed(exception);
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);

        // Preparation failure never releases the replay intent. Avoid waiting on Replay()'s own turn.
        CompletionNotification = quarantine
            ? NotifyObserverOfUnpreparedReplay(observer)
            : NotifyObserverOfCompletion(observer, false, new Dictionary<Key, EventSequenceNumber>(), [], EventSequenceNumber.Unavailable);
    }

    /// <inheritdoc/>
    protected override async Task OnAllStepsCompleted()
    {
        if (_replaced)
        {
            // A replaced job rebuilt nothing the replacement does not own: finalizing, abandoning or reporting would act on its replay.
            return;
        }

        if (State.Status == JobStatus.Removing)
        {
            // Removal was accepted and persisted before the steps stopped, so nothing is promoted even if every step succeeded.
            await CancelReplay();
            return;
        }

        JobFailures.Completed(ServiceProvider, "replay", State.Progress);
        _gauge.Release();
        await EnsureReplaySupported();
        using var scope = logger.BeginJobScope(JobId, JobKey);

        // A refusal propagates from here, its notification already scheduled, so nothing reports the replay as completed
        // and the observer does not advance past work that was never promoted.
        var ending = await EndCompletedReplay(promote: AllStepsCompletedSuccessfully);

        if (!AllStepsCompletedSuccessfully)
        {
            if (State.LastHandledEventSequenceNumber.IsActualValue)
            {
                logger.NotAllEventsWereHandled(nameof(ReplayObserver), State.LastHandledEventSequenceNumber);
            }
            else
            {
                logger.NoEventsWereHandled(nameof(ReplayObserver));
            }
        }

        if (ending == ReplayEnding.Replaced)
        {
            // A newer replay owns the observer already.
            return;
        }

        if (ending == ReplayEnding.NothingReplayed)
        {
            // Not awaited, for the same reason as the completion notification below.
            CompletionNotification = ReleaseWithNothingReplayed(Request);
            return;
        }

        if (_hold is not null)
        {
            // Fails the job, which is never resumed. The observer stays in replay without a job, which its watchdog answers with
            // a new replay. The job is kept, so an operator can see it and the watchdog can space out the replays that follow.
            throw _hold;
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);

        var canResolve = ending == ReplayEnding.Finalized && AllStepsCompletedSuccessfully && State.HandledAllEvents && State.LastHandledEventSequenceNumber.IsActualValue;
        Dictionary<Key, EventSequenceNumber> coveredPartitions = [];
        EventType[] eventTypes = [];
        if (canResolve)
        {
            try
            {
                // A projection's single ordered step covers every partition up to its own global watermark.
                // Reactors and reducers have independent steps: only a successful result from that partition counts.
                coveredPartitions = Request.ObserverType == ObserverType.Projection || State.ReplayedInOneSweep
                    ? State.FailedPartitionKeys.Union(await PartitionsHeldBack(observer)).ToDictionary(_ => _, _ => State.LastHandledEventSequenceNumber)
                    : State.ReplayPartitionSteps
                        .Where(_ => _.LastHandledEventSequenceNumber.IsActualValue)
                        .ToDictionary(_ => _.Partition, _ => _.LastHandledEventSequenceNumber);

                // An empty request resolves its event types inside the step at read time. We cannot
                // prove what that step read from the definition at completion, so retain those failures.
                eventTypes = Request.EventTypes.ToArray();
            }
            catch (Exception exception)
            {
                logger.ReplayCompletionNotificationFailed(exception);
                canResolve = false;
            }
        }

        // Do not await from job.Start's turn: Replay() on the observer may still be waiting on us.
        // The notification is kept and retried rather than dropped, so a failed one is not silently lost.
        CompletionNotification = ending == ReplayEnding.Abandoned
            ? NotifyObserverOfRefusal(observer, Request)
            : NotifyObserverOfCompletion(observer, canResolve, coveredPartitions, eventTypes, State.LastHandledEventSequenceNumber);
    }

    /// <summary>
    /// Gets the partitions the observer holds deliveries back for, so it does not read again what a walk of every partition has read (#7336).
    /// </summary>
    /// <param name="observer">The observer that was replayed.</param>
    /// <returns>The partitions; none when the observer does not answer, which only costs it another read.</returns>
    async Task<IEnumerable<Key>> PartitionsHeldBack(IObserver observer)
    {
        try
        {
            return (await observer.GetState()).HeldBackDeliveries?.Select(_ => _.Partition).ToArray() ?? [];
        }
        catch (Exception exception)
        {
            logger.HeldBackPartitionsNotRead(exception, Request.ObserverKey.ObserverId);
            return [];
        }
    }

    /// <inheritdoc/>
    protected override JobDetails GetJobDetails() => $"{Request.ObserverKey.ObserverId}";

    /// <summary>
    /// Ends the replay on every silo, promoting what it rebuilt only when that is safe.
    /// </summary>
    /// <remarks>
    /// If any step failed or stopped, what the replay rebuilt is partial or missing, and promoting it would replace
    /// complete data with it. The replay is abandoned instead and the read model keeps the state it had before the
    /// replay started. A reactor's replay rebuilds nothing and is always ended as before, also when the replay is cancelled.
    /// </remarks>
    /// <param name="promote">Whether every step completed successfully.</param>
    /// <returns>True if the replay was finalized; false if it was abandoned.</returns>
    async Task<bool> FinalizeOrAbandon(bool promote)
    {
        await EnsureReplaySupported();
        return await EndOrAbandon(promote);
    }

    async Task<bool> EndOrAbandon(bool promote)
    {
        if (!promote && Request.ObserverType != ObserverType.Reactor)
        {
            logger.AbandoningReplay(Request.ObserverKey.ObserverId);
            await replayStateServiceClient.AbandonReplayFor(State.ObserverDetails with { ReplayJobId = JobId.Value });
            return false;
        }

        await replayStateServiceClient.EndReplayFor(State.ObserverDetails with { ReplayJobId = JobId.Value });
        return true;
    }

    /// <summary>
    /// Cancels the replay of a removed job: ends it on every silo without promoting it, then releases the observer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The observer is released only once every silo has ended the replay. Until then nothing releases it, neither
    /// the cancellation nor a refusal: a silo still in replay would write live events to the abandoned output while the
    /// observer moves past them.
    /// </para>
    /// <para>
    /// Ownership must be verified before every attempt. Each silo closes only the window owned by this job, and
    /// context storage deletes only an entry owned by this job, even if a replacement starts after the check.
    /// </para>
    /// <para>
    /// When every attempt fails, or the replay is refused, the observer is deliberately not notified. Releasing it
    /// would risk live writes into the abandoned output, which loses data. Leaving it replaying without a job only
    /// risks its watchdog starting the deleted replay again, which is wasteful but safe. The same holds when an earlier
    /// replay may have put its read model in place: the observer's position from before that replay does not fit it.
    /// </para>
    /// </remarks>
    async Task CancelReplay()
    {
        using var scope = logger.BeginJobScope(JobId, JobKey);
        logger.CancellingReplay(Request.ObserverKey.ObserverId);
        if (!await EndCancelledReplay())
        {
            return;
        }

        if (ReleasesAbandonedReplayAtRetainedCursor && await HoldForEarlierReplays(null) is { } unconfirmed)
        {
            logger.UnconfirmedReplayKeptReplaying(unconfirmed, Request.ObserverKey.ObserverId);
            return;
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);

        // Do not await from job.Start's turn, for the same reason as the completion notification.
        CompletionNotification = NotifyObserverWithRetry(() => observer.ReplayCancelled(Request, JobId));
    }

    async Task<bool> EndCancelledReplay()
    {
        for (var attempt = 1; ; attempt++)
        {
            if (await ObserverStateForFence() is { } state)
            {
                if (!await MayEndCancelledReplay(state))
                {
                    return false;
                }

                try
                {
                    // Awaited in the job's own turn, so a removal that is reactivated before its state is cleared ends it again.
                    await EndOrAbandon(promote: false);
                    return true;
                }
                catch (Exception exception)
                {
                    logger.CancelledReplayTeardownFailed(exception, Request.ObserverKey.ObserverId, attempt);
                }
            }
            else
            {
                logger.CancelledReplayOwnershipNotVerified(JobId, Request.ObserverKey.ObserverId);
            }

            if (attempt >= MaximumTeardownAttempts)
            {
                logger.CancelledReplayKeptReplaying(Request.ObserverKey.ObserverId);
                return false;
            }

            await Task.Delay(NotificationRetryDelay);
        }
    }

    /// <summary>
    /// Checks, without notifying the observer or failing the job, that this job may still end its replay.
    /// </summary>
    /// <param name="state">The observer state read for this attempt.</param>
    /// <returns>True if this job still owns the observer and the replay is not refused.</returns>
    async Task<bool> MayEndCancelledReplay(ObserverState state)
    {
        if (!OwnsCancelledReplay(state))
        {
            logger.CancelledReplayOwnershipNotVerified(JobId, Request.ObserverKey.ObserverId);
            return false;
        }

        try
        {
            await GlobalProjectionReplay.EnsureSupported(storage, Request.ObserverKey, Request.ObserverType);
            await GenerationInitializationReplay.EnsureContinueAllowed(storage, Request.ObserverKey, Request.ObserverType);
            return true;
        }
        catch (ReplayNotSupported exception)
        {
            logger.CancelledReplayRefused(exception, Request.ObserverKey.ObserverId);
            return false;
        }
    }

    bool OwnsCancelledReplay(ObserverState state)
    {
        // A waiting request has not chosen a job, even when the job being removed carries its epoch.
        if (ObserverJobScope.HasRequestedReplayWaiting(state)) return false;
        if (state.ObserverWideClaim is not { Holder: ClaimHolderKind.ObserverReplay } claim) return false;
        if (claim.Job is { } job && job != JobId.NotSet && job != JobId) return false;

        return Request.OwnershipEpoch is ulong epoch ? claim.Epoch.Value == epoch : claim.Job == JobId;
    }

    Task NotifyObserverOfRefusal(IObserver observer, ReplayObserverRequest request) => NotifyObserverWithRetry(() => observer.ReleaseRefusedReplay(request, JobId));

    Task NotifyObserverOfUnpreparedReplay(IObserver observer) => NotifyObserverWithRetry(() => observer.ReplayStepsCouldNotBePrepared(Request, JobId));

    Task NotifyObserverOfCompletion(IObserver observer, bool canResolve, IReadOnlyDictionary<Key, EventSequenceNumber> coveredPartitions, EventType[] eventTypes, EventSequenceNumber lastHandledEventSequenceNumber) =>
        NotifyObserverWithRetry(() => canResolve
            ? observer.ReplayedSuccessfullySince(Request, lastHandledEventSequenceNumber, coveredPartitions, eventTypes, State.ReplayStartedAt, JobId)
            : observer.Replayed(Request, lastHandledEventSequenceNumber, JobId));

    async Task NotifyObserverWithRetry(Func<Task> notify)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await notify();

                return;
            }
            catch (Exception exception)
            {
                logger.ReplayCompletionNotificationFailed(exception);
                if (attempt >= MaximumNotificationAttempts)
                {
                    return;
                }
            }

            await Task.Delay(NotificationRetryDelay);
        }
    }

    async Task DeleteAllOtherJobsForObserver()
    {
        var observerDetails = State.ObserverDetails;
        var (eventStore, namespaceName) = (observerDetails.Key.EventStore, observerDetails.Key.Namespace);
        var jobsManager = GrainFactory.GetJobsManager(eventStore, namespaceName);
        var jobs = await jobsManager.GetAllJobs();
        jobs = jobs.Where(job => job.Request is IObserverJobRequest observerJobRequest && observerJobRequest.ObserverKey == observerDetails.Key).ToImmutableList();

        // Another replay job is deleted only when its epoch is strictly older than this job's. A job without an epoch on
        // either side falls back to creation order.
        // The failed replays are kept as well, until they expire: the observer's watchdog counts them to space out the next ones,
        // and a later replay reads in them whether an earlier read model may be live.
        var failedReplays = FailedReplays.Of(jobs, observerDetails.Key).Select(job => job.Id).ToHashSet();
        var deletable = jobs.Where(job => job.Id != State.Id && !failedReplays.Contains(job.Id) && !IsKeptBeside(job)).ToList();

        // Ownership may have moved to a newer replay while the jobs were listed. Then nothing here is this job's to delete.
        await EnsureNotReplaced();
        var deleteAllOtherJobsForObserver = deletable
            .Select(job => jobsManager.Delete(job.Id));
        await Task.WhenAll(deleteAllOtherJobsForObserver);
    }

    bool IsKeptBeside(JobState job) =>
        job.Request is ReplayObserverRequest other &&
        (Request.OwnershipEpoch is ulong own && other.OwnershipEpoch is ulong otherEpoch
            ? otherEpoch >= own
            : job.Created > State.Created);

    async Task EnsureReplaySupported(ReplayObserverRequest? request = null)
    {
        request ??= Request;
        try
        {
            await GlobalProjectionReplay.EnsureSupported(storage, request.ObserverKey, request.ObserverType, State, WriteStateAsync);
            await GenerationInitializationReplay.EnsureContinueAllowed(storage, request, State, WriteStateAsync);
        }
        catch (ReplayNotSupported)
        {
            if (!_refusalNotificationScheduled)
            {
                _refusalNotificationScheduled = true;
                var observer = GrainFactory.GetGrain<IObserver>(request.ObserverKey);

                // Refusal is not completion: it must not replace the observer's retained cursor.
                // Do not await the observer from Start: its replay turn may still be waiting for this job.
                CompletionNotification = NotifyObserverOfRefusal(observer, request);
            }

            throw;
        }
    }
}
