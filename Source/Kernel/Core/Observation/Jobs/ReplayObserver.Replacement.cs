// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Detects that a replay job was replaced by a newer replay, by the ownership epoch it was stamped with. A job without
/// an epoch (persisted before epochs, or started while claims were untrusted) cannot be judged and keeps the
/// creation-order behavior.
/// </content>
public partial class ReplayObserver
{
    /// <summary>
    /// How often a running replay job checks whether a newer replay holds the observer.
    /// </summary>
    internal static readonly TimeSpan ReplacementCheckInterval = TimeSpan.FromSeconds(5);

    IGrainTimer? _replacementCheck;

    /// <inheritdoc/>
    protected override async Task OnBeforeDispatchingJobSteps(JobStepDispatchContext context)
    {
        await base.OnBeforeDispatchingJobSteps(context);
        if (Request.OwnershipEpoch is null || _replacementCheck is not null)
        {
            return;
        }

        _replacementCheck = this.RegisterGrainTimer(
            _ => StopIfReplaced(),
            new GrainTimerCreationOptions { DueTime = ReplacementCheckInterval, Period = ReplacementCheckInterval });
    }

    /// <summary>
    /// Stops the job when a newer replay holds the observer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task StopIfReplaced()
    {
        if (State.Status is not (JobStatus.Running or JobStatus.StartingSteps))
        {
            DisposeReplacementCheck();
            return;
        }

        if (State.Status == JobStatus.StartingSteps)
        {
            return;
        }

        var state = await ObserverStateForFence();
        if (!IsReplacedIn(state))
        {
            return;
        }

        logger.StoppingReplacedReplay(JobId, Request.ObserverKey.ObserverId);
        var stopped = await Stop();
        if (stopped.IsSuccess)
        {
            DisposeReplacementCheck();
        }
    }

    bool CanJudgeReplacementIn(ObserverState? state) =>
        Request.OwnershipEpoch is not null && state?.ObserverWideClaim is not null;

    bool IsReplacedIn(ObserverState? state) =>
        CanJudgeReplacementIn(state) && ObserverJobScope.IsObsolete(Request, state!);

    async Task<ObserverState?> ObserverStateForFence()
    {
        try
        {
            return await GrainFactory.GetGrain<IObserver>(Request.ObserverKey).GetState();
        }
        catch (Exception exception)
        {
            logger.CouldNotCheckForReplacement(exception);
            return null;
        }
    }

    void DisposeReplacementCheck()
    {
        _replacementCheck?.Dispose();
        _replacementCheck = null;
    }
}
