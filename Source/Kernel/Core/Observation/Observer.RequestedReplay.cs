// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// Gets whether a requested replay is stored and still without a job.
    /// </summary>
    internal bool HasRequestedReplayWaiting => ObserverJobScope.HasRequestedReplayWaiting(State);

    /// <summary>
    /// Gets the epoch of the waiting replay while it may start work.
    /// </summary>
    internal ulong? StartableWaitingReplayEpoch => HasRequestedReplayWaiting && CanGrantClaims() && _subscription.IsSubscribed && !IsQuarantined
        ? State.ObserverWideClaim!.Epoch.Value
        : null;

    /// <inheritdoc/>
    public async Task<ReplayRequestOutcome> RequestReplay()
    {
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (_removed)
        {
            logger.RequestedReplayRefused();
            return ReplayRequestOutcome.Refused;
        }

        var replacesWaiting = HasRequestedReplayWaiting;
        if (!replacesWaiting)
        {
            try
            {
                if (await Replay() != JobId.NotSet || (State.RunningState == ObserverRunningState.Replaying && !HasRequestedReplayWaiting))
                {
                    return ReplayRequestOutcome.Started;
                }
            }
            catch (ReplayNotSupported exception)
            {
                logger.RequestedReplayNotSupported(exception);
                return ReplayRequestOutcome.Refused;
            }
        }

        // Only read models can be rebuilt late: a reactor replaying whenever its client returns repeats side effects.
        if (IsRetired || !Definition.IsReplayable || Definition.Type is not (ObserverType.Projection or ObserverType.Reducer))
        {
            logger.RequestedReplayRefused();
            return ReplayRequestOutcome.Refused;
        }

        if (!_observerExists)
        {
            return ReplayRequestOutcome.NeverObserved;
        }

        await using var admission = await AdmitRehearsalObserverStart();
        if (!await StoreWaitingReplay())
        {
            return ReplayRequestOutcome.Refused;
        }

        logger.RequestedReplayIsWaiting(_subscription.IsSubscribed, IsQuarantined);

        // A subscription can have arrived after the start was refused and before the request was stored.
        if (!replacesWaiting && _subscription.IsSubscribed && !IsQuarantined && State.RunningState != ObserverRunningState.Replaying)
        {
            await TransitionTo<Routing>();
        }

        return State.RunningState == ObserverRunningState.Replaying && !HasRequestedReplayWaiting
            ? ReplayRequestOutcome.Started
            : ReplayRequestOutcome.Pending;
    }

    /// <summary>
    /// Records the job of the requested replay that was waiting for one; does nothing when none was.
    /// </summary>
    /// <param name="job">The <see cref="JobId"/> of the job that runs the replay.</param>
    /// <param name="epoch">The epoch of the waiting request that selected the job.</param>
    /// <remarks>
    /// Persisted by the write that ends the entry into replay. If that write is lost, the job is found again by its epoch.
    /// </remarks>
    internal void RequestedReplayRunsAs(JobId job, ulong epoch)
    {
        if (_shadowClaims.ObserverWide is { Holder: ClaimHolderKind.ObserverReplay } claim && claim.Epoch.Value == epoch && claim.Job == JobId.NotSet)
        {
            AttachObserverWideJob(claim.Epoch.Value, job);
            ResetWaitingReplayStartBackoff();
        }
    }

    async Task<bool> StoreWaitingReplay()
    {
        var wasReplaying = State.IsReplaying;
        var stored = false;
        State = State with { IsReplaying = true };
        InvalidateLagGauge();

        try
        {
            // The claim is what keeps an earlier job from being resumed, so without it the request does not count as stored.
            // Another call can have written the state meanwhile. When the observer moved before this write, it can grant no
            // claims any more.
            stored = await GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, JobId.NotSet, EventSequenceNumber.First) is not null && CanGrantClaims();
        }
        finally
        {
            if (!stored)
            {
                State = State with { IsReplaying = wasReplaying };
                InvalidateLagGauge();
            }
        }

        if (stored)
        {
            ResetWaitingReplayStartBackoff();
        }
        else
        {
            logger.RequestedReplayWasNotStored(_observerId);
        }

        return stored;
    }
}
