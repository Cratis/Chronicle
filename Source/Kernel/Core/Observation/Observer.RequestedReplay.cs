// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// The replay jobs deleted so a waiting replay can not resume them. Their cancellation reports must not end that replay.
    /// </summary>
    readonly HashSet<JobId> _replayJobsDeletedForWaitingReplay = [];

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
        if (!await DeleteStoppedReplays() || !await StoreWaitingReplay())
        {
            return ReplayRequestOutcome.Refused;
        }

        logger.RequestedReplayIsWaiting(_subscription.IsSubscribed, IsQuarantined);

        // A subscription can have arrived after the start was refused and before the request was stored.
        if (_subscription.IsSubscribed && !IsQuarantined && State.RunningState != ObserverRunningState.Replaying)
        {
            await TransitionTo<Routing>();
        }

        return State.RunningState == ObserverRunningState.Replaying ? ReplayRequestOutcome.Started : ReplayRequestOutcome.Pending;
    }

    /// <summary>
    /// Deletes the stopped replay jobs of this observer, so the waiting replay can not resume from where one of them got to.
    /// </summary>
    /// <returns>True when none of them is left to resume; false when that could not be verified.</returns>
    /// <remarks>
    /// The job storage is read, as the jobs manager reports a failed lookup as no jobs, and read again after deleting,
    /// as a failed delete is not reported either.
    /// </remarks>
    async Task<bool> DeleteStoppedReplays()
    {
        var stopped = await GetStoppedReplays();
        if (stopped is null || stopped.Length == 0)
        {
            return stopped is not null;
        }

        foreach (var job in stopped)
        {
            _replayJobsDeletedForWaitingReplay.Add(job);
            await _jobsManager.Delete(job);
        }

        var listed = await GetStoppedReplays();
        if (listed is null)
        {
            return false;
        }

        var remaining = listed.Intersect(stopped).ToArray();
        if (remaining.Length == 0)
        {
            return true;
        }

        _replayJobsDeletedForWaitingReplay.ExceptWith(remaining);
        logger.RequestedReplayCouldNotDeleteStoppedReplays(_observerId, string.Join(", ", remaining));
        return false;
    }

    async Task<JobId[]?> GetStoppedReplays()
    {
        var lookup = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobsOf<IReplayObserver>();
        if (!lookup.TryGetResult(out var jobs))
        {
            if (lookup.TryGetException(out var exception))
            {
                logger.RequestedReplayCouldNotReadJobs(exception, _observerId);
            }

            return null;
        }

        return [.. jobs
            .Where(job => job.Status == JobStatus.Stopped && job.Request is ReplayObserverRequest request && request.ObserverKey == _observerKey)
            .Select(job => job.Id)];
    }

    async Task<bool> StoreWaitingReplay()
    {
        var wasReplaying = State.IsReplaying;
        var writes = _persistedStateWrites;
        State = State with { IsReplaying = true };
        InvalidateLagGauge();

        try
        {
            // The new claim makes work started under the earlier one obsolete. Granting it stores the state; without
            // a grant the state is stored on its own.
            if (await GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, EventSequenceNumber.First) is null)
            {
                await WriteStateAsync();
            }
        }
        finally
        {
            // A write can be skipped without failing, for example when ownership was relinquished.
            if (writes == _persistedStateWrites)
            {
                State = State with { IsReplaying = wasReplaying };
                InvalidateLagGauge();
            }
        }

        if (writes != _persistedStateWrites)
        {
            return true;
        }

        logger.RequestedReplayWasNotStored(_observerId);
        return false;
    }
}
