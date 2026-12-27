// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    ObserverWideClaim? _terminalCatchUpFence;
    ObserverWideClaim? _missingTerminalCatchUp;
    bool _checkingTerminalCatchUp;
    TaskCompletionSource? _terminalCatchUpCheck;
    JobId? _terminalCatchUpInFlight;
    JobId? _lastRecoveredTerminalCatchUp;
    bool _settleRecoveredCatchUpInObserving;

    bool IsCheckingTerminalCatchUp => _subscription.IsSubscribed && !IsObserverReplaying() &&
        _terminalCatchUpFence is not null && _terminalCatchUpFence == _shadowClaims.ObserverWide;

    /// <summary>
    /// Takes the pending settlement of a recovered catch-up, and resumes live delivery if there was one.
    /// </summary>
    /// <returns>True if a settlement was pending.</returns>
    internal bool TakeRecoveredCatchUpSettlement()
    {
        var settle = _settleRecoveredCatchUpInObserving;
        _settleRecoveredCatchUpInObserving = false;
        if (settle) ResumeLiveDeliveryAfterWalk();
        return settle;
    }

    /// <summary>
    /// Applies a terminal job's unprocessed conclusion before the routing turn can release its holds or choose a cursor.
    /// </summary>
    /// <param name="beforeReplacement">Whether a still-running named job must prevent a replacement from being granted.</param>
    /// <returns>Whether it is safe to continue routing or grant the replacement.</returns>
    internal async Task<bool> RecoverTerminalCatchUp(bool beforeReplacement = false)
    {
        if (_shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverCatchUp, Job: { } jobId } claim || jobId == JobId.NotSet || IsObserverReplaying()) return true;
        var subscription = _subscription;
        if (!subscription.IsSubscribed || _checkingTerminalCatchUp || _catchUpConclusionsInFlight != 0) return false;
        if (_missingTerminalCatchUp == claim) return true;

        _terminalCatchUpFence = claim;
        _checkingTerminalCatchUp = true;
        var checkedClaim = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _terminalCatchUpCheck = checkedClaim;
        try
        {
            var job = await ReadConcludingCatchUpJob(jobId);
            if (claim != _shadowClaims.ObserverWide || !ReferenceEquals(subscription, _subscription) || _catchUpConclusionsInFlight != 0 || IsObserverReplaying()) return false;
            if (job is null)
            {
                // Success clears the row. The exception is a job older than seven days whose terminal row was
                // removed by retention before its callback was processed. Do not rewind every successful walk for it.
                _missingTerminalCatchUp = claim;
                logger.TerminalCatchUpNotFound(jobId, _observerKey);
            }
            else if (job.Status is JobStatus.CompletedSuccessfully or JobStatus.CompletedWithFailures or JobStatus.Failed)
            {
                if (!await ApplyTerminalCatchUp(jobId, job)) return false;
            }

            _terminalCatchUpFence = null;
            QueueUnownedHeldBackDeliveries();

            // An earlier outstanding-jobs listing can miss a job whose own row still says it is active.
            // Keep its claim even if the job becomes terminal just after this read.
            return !beforeReplacement || job?.Status is not (JobStatus.PreparingJob or JobStatus.PreparingSteps or JobStatus.StartingSteps or JobStatus.Running);
        }
        catch (Exception ex)
        {
            logger.TerminalCatchUpRecoveryFailed(jobId, _observerKey, ex);
            return false;
        }
        finally
        {
            _checkingTerminalCatchUp = false;
            _terminalCatchUpCheck = null;
            checkedClaim.TrySetResult();
        }
    }

    async Task<bool> CheckTerminalCatchUp()
    {
        if (!_subscription.IsSubscribed || IsCatchUpEnded() || IsObserverReplaying() ||
            await GetCurrentState() is Routing ||
            _shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverCatchUp, Job: not null } claim)
        {
            return false;
        }

        // In Routing, CheckDeferredRouting owns the retry. Elsewhere a terminal job may have no partition holds
        // to trigger CheckJobTasks (for example after the last hold was durably transferred).
        if (!await RecoverTerminalCatchUp()) return true;
        if (claim == _shadowClaims.ObserverWide) return false;
        if (!IsCatchUpEnded() && _subscription.IsSubscribed) await TransitionTo<Routing>();
        return true;
    }

    async Task<bool> ApplyTerminalCatchUp(JobId jobId, JobStateWithLastHandledEvent job)
    {
        _terminalCatchUpInFlight = jobId;
        BeginCatchUpConclusion();
        try
        {
            var overflowed = job.IncompletePartitionsOverflowed;

            // Only an all-successful job could have reported a scanned position. An incomplete job may have
            // persisted a later position from a different step that successfully handled its entire partition.
            var scanned = !overflowed && job.Progress.SuccessfulSteps == job.Progress.TotalSteps && job.IncompletePartitions is not { Count: > 0 }
                ? job.LastScannedEventSequenceNumber
                : EventSequenceNumber.Unavailable;
            var handled = overflowed ? EventSequenceNumber.Unavailable : job.LastHandledEventSequenceNumber;
            var concluded = await ApplyCatchUpConclusion(jobId, handled, scanned, job);
            if (concluded is not bool madeProgress)
            {
                if (!overflowed || !IsBackingOffIncompleteCatchUp) return false;
                _lastRecoveredTerminalCatchUp = jobId;
                return true;
            }

            _lastRecoveredTerminalCatchUp = jobId;
            RememberConcludedCatchUpJob(jobId);
            await FinishAppliedCatchUpConclusion();
            _settleRecoveredCatchUpInObserving = await NoteCatchUpLap(madeProgress);
            return true;
        }
        finally
        {
            _terminalCatchUpInFlight = null;
            EndCatchUpConclusion();
            await ApplyPendingPartitionFailureQuarantine();
        }
    }
}
