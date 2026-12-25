// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Claims;
using Cratis.Chronicle.Storage.Observation;

#pragma warning disable RCS1075 // Shadow diagnostics are write-only: a failing logger must never affect the observer

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    ShadowClaimLedger _shadowClaims = new();

    void RestoreShadowClaims() => GuardShadowClaims(RestoreShadowLedger, ShadowRestoreFailed);

    void RestoreShadowLedger()
    {
        _shadowClaims = ShadowClaimLedger.Restore(State.PartitionClaims, State.ObserverWideClaim, State.OwnershipRevision, out var legacy);
        _claimsTrusted = true;

        // Where a partition without a claim of its own has to continue is recorded only here, so routing takes it over first.
        if (ShadowCatchingUpPartitions().All(_ => _shadowClaims.ClaimFor(_) is not null)) DropCatchUpClaimWithoutJob();

        if (legacy)
        {
            logger.ShadowClaimsSeededFromLegacyState(_observerId);
        }
        else
        {
            ReportShadowDivergences(_shadowClaims.Compare(State.ReplayingPartitions, ShadowCatchingUpPartitions(), IsObserverReplaying()));
        }

        // Compare already reported stale claims. Reconciliation on activation must not count them a second time.
        _shadowClaims.Reconcile(State.ReplayingPartitions, ShadowCatchingUpPartitions(), IsObserverReplaying(), ShadowResumePosition());
    }

    /// <summary>
    /// Drops an observer-wide catch-up claim stored with an empty job id.
    /// </summary>
    /// <remarks>
    /// Earlier versions stored it when a catch-up got no job, after the attempt had ended, so no job ever takes it over.
    /// It refuses every job without an epoch until other work replaces it (#7139). A claim whose job is null is different:
    /// it is granted before its job starts, and that job can be running.
    /// </remarks>
    void DropCatchUpClaimWithoutJob()
    {
        if (_shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverCatchUp } claim || claim.Job != JobId.NotSet) return;

        _shadowClaims.HandOverObserverWide();
        logger.DroppedCatchUpClaimWithoutJob(_observerId, claim.ResumePosition, State.NextEventSequenceNumber);
    }

    void ShadowRestoreFailed(Exception exception)
    {
        // Keep every claim that can be read: it is what tells routing that a replay hold must be settled, and which job
        // owned it. The record is still incomplete, so no epoch is stamped on new work until it is restored as a whole.
        _claimsTrusted = false;
        _shadowClaims = new();
        _shadowClaims = ShadowClaimLedger.RestoreReadable(State.PartitionClaims, State.ObserverWideClaim, State.OwnershipRevision);
        logger.ShadowClaimsRestoreFailed(_observerId, exception);
    }

    (IEnumerable<PartitionClaim>? Claims, ObserverWideClaim? Wide, OwnershipRevision? Revision) ShadowClaimsSnapshot()
    {
        var snapshot = (Claims: State.PartitionClaims, Wide: State.ObserverWideClaim, Revision: State.OwnershipRevision);
        try
        {
            if (!_shadowClaims.IsAligned(State.ReplayingPartitions, ShadowCatchingUpPartitions(), IsObserverReplaying()))
            {
                if (IsObserverReplaying()) ClaimPartitionsBeforeObserverReplay();

                // Reconcile reports stale releases, but silently seeds missing claims. Report those before they are repaired.
                ReportShadowDivergences(_shadowClaims.Compare(State.ReplayingPartitions, ShadowCatchingUpPartitions(), IsObserverReplaying())
                    .Where(_ => _.Divergence == ShadowClaimDivergence.DerivedSetWithoutClaim).ToArray());
                ReportShadowDivergences(_shadowClaims.Reconcile(State.ReplayingPartitions, ShadowCatchingUpPartitions(), IsObserverReplaying(), ShadowResumePosition()));
            }

            snapshot = _shadowClaims.Snapshot();
        }
        catch (Exception exception)
        {
            ReportShadowClaimsFailure(exception);
        }

        return snapshot;
    }

    /// <summary>
    /// Gets the partitions whose catch-up hold the claim ledger is compared against.
    /// </summary>
    /// <returns>The held partitions without a stored failure.</returns>
    /// <remarks>
    /// A failed partition keeps its catch-up hold, but its catch-up no longer runs and the failed-partition recovery
    /// retries it under no claim. A lost catch-up still needs its claim until the failure is durable: after a reload,
    /// a wide catch-up could otherwise mistake the hold for one of its own registrations.
    /// </remarks>
    ISet<Key> ShadowCatchingUpPartitions() =>
        State.CatchingUpPartitions.Any(HasStoredFailure)
            ? State.CatchingUpPartitions.Where(partition => !HasStoredFailure(partition)).ToHashSet()
            : State.CatchingUpPartitions;

    void ShadowHandOverFailedPartition(Key partition) => ShadowHandOverPartition(partition, ClaimHolderKind.PartitionCatchUp);

    bool IsObserverReplaying() => State.IsReplaying || State.RunningState == ObserverRunningState.Replaying;

    EventSequenceNumber ShadowResumePosition() => State.LastHandledEventSequenceNumber.IsActualValue
        ? State.LastHandledEventSequenceNumber.Next()
        : EventSequenceNumber.First;

    void ShadowHandOverPartition(Key partition, ClaimHolderKind holder)
    {
        try
        {
            _shadowClaims.HandOver(partition, holder);
        }
        catch (Exception exception)
        {
            ReportShadowClaimsFailure(exception);
        }
    }

    void ShadowGrantObserverWide(ClaimHolderKind kind, JobId? job, EventSequenceNumber resume)
    {
        try
        {
            ReportShadowDivergences(_shadowClaims.GrantObserverWide(kind, job, resume));
        }
        catch (Exception exception)
        {
            ReportShadowClaimsFailure(exception);
        }
    }

    void ReportShadowClaimsFailure(Exception exception)
    {
        try
        {
            logger.ShadowClaimsFailed(_observerId, exception);
        }
        catch (Exception)
        {
            // A failing diagnostic logger must not turn write-only shadow data into a delivery failure.
        }
    }

    void ReportShadowDivergences(IReadOnlyList<(Key? Partition, ShadowClaimDivergence Divergence)> divergences)
    {
        for (var i = 0; i < divergences.Count; i++)
        {
            var (partition, divergence) = divergences[i];
            logger.ShadowClaimDivergence(_observerId, divergence, partition?.ToString());
            _metrics?.ClaimDivergence(divergence);
        }
    }

    /// <summary>
    /// Isolates shadow diagnostics from delivery, including failures in diagnostic logging itself.
    /// </summary>
    /// <param name="action">The shadow-only operation.</param>
    /// <param name="reportFailure">Reports the failure; when omitted, the generic shadow failure is logged.</param>
    /// <remarks>
    /// Shadow claims have no effect boundary: they are diagnostics only, never authority for delivery.
    /// This deliberate exception to effect-boundary error handling must not change observer behavior.
    /// </remarks>
    void GuardShadowClaims(Action action, Action<Exception>? reportFailure = null)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            try
            {
                if (reportFailure is null)
                {
                    logger.ShadowClaimsFailed(_observerId, exception);
                }
                else
                {
                    reportFailure(exception);
                }
            }
            catch (Exception)
            {
                // A failing diagnostic logger must not turn write-only shadow data into a delivery failure.
            }
        }
    }
}
