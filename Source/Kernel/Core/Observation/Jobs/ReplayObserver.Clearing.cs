// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Clears the replay target before dispatch and recovers an interrupted clear only when the step records prove it is safe.
/// </content>
public partial class ReplayObserver
{
    Task? _clearingReplayTarget;

    async Task<bool> ClearIsOwed()
    {
        // The status proves nothing: resuming a stopped job records Running before this is asked.
        if (State.ReplayTargetCleared || State.Progress.TotalSteps <= 0)
        {
            return false;
        }

        var stored = await Storage.JobSteps.GetForJob(JobId);
        stored.RethrowError();
        var steps = stored.AsT0;

        // A successful step can delete its record. Scheduled is saved before dispatch, and its history survives a
        // refusal or retry that restores Unknown. A stop that reaches a step before its dispatch records only Stopped.
        // Only a complete set of prepared steps with no other history proves no dispatch.
        return steps.Count == State.Progress.TotalSteps && steps.Count > 0 && steps.All(step =>
            step is { IsPrepared: true, Status: JobStepStatus.Unknown or JobStepStatus.Stopped } &&
            step.StatusChanges.All(change => change.Status is JobStepStatus.Stopped));
    }

    async Task BeginReplay()
    {
        // Join the clear even if its flag is already set in memory: the write may still be outstanding.
        if (_clearingReplayTarget is { } pending)
        {
            await pending;
            return;
        }
        if (State.ReplayTargetCleared)
        {
            return;
        }

        var clear = ClearReplayTarget();
        _clearingReplayTarget = clear;
        try
        {
            await clear;
        }
        finally
        {
            _clearingReplayTarget = null;
        }
    }

    async Task ClearReplayTarget()
    {
        await replayStateServiceClient.BeginReplayFor(State.ObserverDetails with { ReplayJobId = JobId.Value });
        State.ReplayTargetCleared = true;
        try
        {
            await WriteStateAsync();
        }
        catch
        {
            State.ReplayTargetCleared = false;
            throw;
        }
    }
}
