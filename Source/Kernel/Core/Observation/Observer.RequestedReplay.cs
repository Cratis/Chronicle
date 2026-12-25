// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    public async Task<ReplayRequestOutcome> RequestReplay()
    {
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (_removed)
        {
            logger.RequestedReplayRefused();
            return ReplayRequestOutcome.Refused;
        }

        try
        {
            if (await Replay() != JobId.NotSet || State.RunningState == ObserverRunningState.Replaying)
            {
                return ReplayRequestOutcome.Started;
            }
        }
        catch (ReplayNotSupported exception)
        {
            logger.RequestedReplayNotSupported(exception);
            return ReplayRequestOutcome.Refused;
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
        await StoreWaitingReplay();
        logger.RequestedReplayIsWaiting(_subscription.IsSubscribed, IsQuarantined);

        // A subscription can have arrived after the start was refused and before the request was stored.
        if (_subscription.IsSubscribed && !IsQuarantined && State.RunningState != ObserverRunningState.Replaying)
        {
            await TransitionTo<Routing>();
        }

        return State.RunningState == ObserverRunningState.Replaying ? ReplayRequestOutcome.Started : ReplayRequestOutcome.Pending;
    }

    async Task StoreWaitingReplay()
    {
        State = State with { IsReplaying = true };
        InvalidateLagGauge();

        // The new claim makes a replay job stopped earlier obsolete, so the waiting replay starts from the first event.
        // Granting it stores the state; without a grant the state is stored on its own.
        if (await GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, EventSequenceNumber.First) is null)
        {
            await WriteStateAsync();
        }
    }
}
