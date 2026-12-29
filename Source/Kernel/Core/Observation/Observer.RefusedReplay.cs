// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    /// <remarks>Sent by jobs on silos that predate replay epochs and job ids. Such a report names no job, so it is acted on as before, even if a replacement replay now runs (#6735).</remarks>
    public Task ReleaseRefusedReplay() => ReleaseRefusedReplay(null);

    /// <inheritdoc/>
    public Task ReleaseRefusedReplay(ulong? ownershipEpoch) => ReleaseRefusedReplay(ownershipEpoch, JobId.NotSet);

    /// <inheritdoc/>
    public async Task ReleaseRefusedReplay(ulong? ownershipEpoch, JobId jobId)
    {
        if (IgnoresStaleRelease(ClaimHolderKind.ObserverReplay, null, ownershipEpoch)) return;
        if (await IsFromAReplacedReplayJob(jobId, ReplayRefusalReport)) return;
        if (IsReportFromBlockingReplay(ownershipEpoch, jobId)) return;
        if (IsRetired || _removed || !KeyOwnsDefinition || (!State.IsReplaying && State.RunningState != ObserverRunningState.Replaying)) return;

        await ReleaseReplayAtRetainedCursor();
    }

    /// <inheritdoc/>
    public async Task ReplayCancelled(ulong? ownershipEpoch, JobId jobId)
    {
        if (IgnoresStaleRelease(ClaimHolderKind.ObserverReplay, null, ownershipEpoch)) return;
        if (await IsFromAReplacedReplayJob(jobId, ReplayCancellationReport)) return;

        // No job owns a waiting request. A blocker's cancellation can arrive after reactivation has forgotten it.
        if (HasRequestedReplayWaiting) return;
        if (IsRetired || _removed || !KeyOwnsDefinition || (!State.IsReplaying && State.RunningState != ObserverRunningState.Replaying)) return;

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        logger.ReplayWasCancelled();
        await ReleaseReplayAtRetainedCursor();
    }

    /// <inheritdoc/>
    /// <remarks>Sent by jobs on silos that predate replay epochs and job ids. Such a report names no job, so it is acted on as before, even if a replacement replay now runs (#6735).</remarks>
    public Task ReplayStepsCouldNotBePrepared() => ReplayStepsCouldNotBePrepared(null);

    /// <inheritdoc/>
    public Task ReplayStepsCouldNotBePrepared(ulong? ownershipEpoch) => ReplayStepsCouldNotBePrepared(ownershipEpoch, JobId.NotSet);

    /// <inheritdoc/>
    public async Task ReplayStepsCouldNotBePrepared(ulong? ownershipEpoch, JobId jobId)
    {
        if (IgnoresStaleRelease(ClaimHolderKind.ObserverReplay, null, ownershipEpoch)) return;
        if (await IsFromAReplacedReplayJob(jobId, ReplayPreparationFailureReport)) return;
        if (IsReportFromBlockingReplay(ownershipEpoch, jobId)) return;
        if (IsRetired || _removed || !KeyOwnsDefinition) return;
        if (!State.IsReplaying && State.RunningState != ObserverRunningState.Replaying) return;

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        logger.ReplayStepsCouldNotBePrepared();
        if (!State.IsReplaying)
        {
            State = State with { IsReplaying = true };
            InvalidateLagGauge();
            await WriteStateAsync();
        }

        if (!IsQuarantined)
        {
            // A refused transition keeps the replay pending for the next routing pass.
            await TransitionTo<QuarantinedObserver>();
        }
    }

    /// <inheritdoc/>
    public Task ReleaseRefusedPartitionReplay(Key partition, EventSequenceNumber heldBackFrom) => ReleaseRefusedPartitionReplay(partition, heldBackFrom, null);

    /// <inheritdoc/>
    public async Task ReleaseRefusedPartitionReplay(Key partition, EventSequenceNumber heldBackFrom, ulong? ownershipEpoch)
    {
        if (IgnoresStaleRelease(ClaimHolderKind.PartitionReplay, partition, ownershipEpoch) || HasQueuedPartitionReplayStart(partition)) return;
        if (IsRetired || _removed || !KeyOwnsDefinition || !State.ReplayingPartitions.Contains(partition)) return;

        if (ContinuedReplayOf(partition) is { } continued)
        {
            // The held-back position is behind the events this replay still has to read, so a new job reads them.
            await HoldContinuedReplay(continued, continued.ResumePosition);
            return;
        }

        await ReleasePartitionReplay(partition, heldBackFrom, ownershipEpoch);
    }

    async Task ReleasePartitionReplay(Key partition, EventSequenceNumber heldBackFrom, ulong? ownershipEpoch)
    {
        // A queued replay reads the partition's counts again, so they have to be back before it starts.
        // Another release or a newer replay may have settled the partition while they were stored.
        if (await RestoreCountsRemovedForReplay(partition))
        {
            if (IgnoresStaleRelease(ClaimHolderKind.PartitionReplay, partition, ownershipEpoch)) return;
            if (IsRetired || _removed || !KeyOwnsDefinition || !State.ReplayingPartitions.Contains(partition)) return;
        }

        ForgetPartitionReplayRetryStarts(partition);

        // Keep ownership until the catch-up decision, but claim no replay coverage or successful delivery.
        Skips.JobStarted(partition);
        var ownership = Skips.OwnershipTicket(partition);
        try
        {
            // Never guess a legacy job's bound from shared progress: other partitions may have advanced it.
            // Persist the quarantined failure before removing the marker, so a crash cannot enable live delivery.
            if (!heldBackFrom.IsActualValue)
            {
                await QuarantineRefusedPartitionWithoutPosition(partition);
            }

            if (await StartPendingPartitionReplay(partition, heldBackFrom)) return;

            var continuedJob = ContinuedReplayOf(partition)?.Job;
            State.ReplayingPartitions.Remove(partition);
            HandOverReplayToCatchUp(partition, continuedJob, heldBackFrom);
            RecordedHandlingState();
            await WriteStateAsync();
            if (heldBackFrom.IsActualValue && !IsQuarantined)
            {
                await ProbeAndStartCatchupJobFrom(partition, heldBackFrom);
            }
        }
        finally
        {
            Skips.Release(partition, ownership);
        }

        EvaluateSuspectedSkips();
    }

    async Task ReleaseReplayAtRetainedCursor()
    {
        ResetWaitingReplayStartBackoff();
        Skips.Reset();
        _pendingPartitionReplays.Clear();
        _queuedPartitionReplayStarts.Clear();
        _countsRemovedForReplay.Clear();
        ForgetFullReplayRetryStarts();
        _retryStartsCoveredByReplay.Clear();
        _ownerlessCatchUps.Clear();
        State = State with
        {
            IsReplaying = false,

            // The retained cursor is already behind what a continued replay still has to read.
            ReplayingPartitions = State.ReplayingPartitions.Where(_ => ContinuedReplayOf(_) is not null).ToHashSet(),

            // Full replay supersedes partition catch-ups. Routing clears these markers too and re-evaluates
            // outstanding work from the retained cursor; refusal must not fabricate any completed coverage.
            CatchingUpPartitions = new HashSet<Key>()
        };
        SeedSuspectedSkipOwnership();
        RecordedHandlingState();
        await WriteStateAsync();
        if (!IsQuarantined)
        {
            await TransitionTo<Routing>();
        }
    }

    async Task SettleRefusedReplayStart(GenerationInitializationReplayNotSupported refusal)
    {
        await ReleaseRefusedReplay();
        if (HasRequestedReplayWaiting)
        {
            logger.WaitingReplayStartRefused(refusal.InnerException, refusal.Message);
        }
        else
        {
            logger.ReleasedRefusedReplayStart(refusal.InnerException, refusal.Message);
        }
    }

    Task QuarantineRefusedPartitionWithoutPosition(Key partition) =>
        QuarantinePartitionWithoutPosition(partition, "Refused legacy partition replay has no persisted held-back position. The unchanged sink cannot be caught up safely; reconcile the sink and select a recovery position before clearing partition quarantine.");

    async Task QuarantinePartitionWithoutPosition(Key partition, string reason)
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            var alreadyFailed = Failures.TryGet(partition, out var existing);
            if (alreadyFailed) WarnAboutLegacyRetryStart(existing!);
            var position = alreadyFailed ? existing!.LastAttempt.SequenceNumber : EventSequenceNumber.Unavailable;
            var failure = failures.State.RegisterAttempt(partition, position, [reason], string.Empty);
            if (alreadyFailed)
            {
                logger.PartitionFailedAgain(partition, position, failure.AttemptsInCurrentBudget);
            }
            else
            {
                logger.PartitionFailed(partition, position, FailureKindCode(FailureKind.Unknown));
            }
            logger.PartitionFailureDetails(partition, [reason], string.Empty);
            failures.State.Quarantine(partition);
            if (!alreadyFailed)
            {
                State = State with { FailedPartitionCount = State.FailedPartitionCount + 1 };
            }

            ChangeAlertState();
            if (_lostCatchUpsNotStored.Contains(partition))
            {
                // The partition claim remains authoritative until the quarantine is durable.
                await PersistLostCatchUpFailure(partition);
                await WriteStateAsync();
            }
            else
            {
                await WriteStateAsync();
                await WriteFailedPartitions();
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }
}
