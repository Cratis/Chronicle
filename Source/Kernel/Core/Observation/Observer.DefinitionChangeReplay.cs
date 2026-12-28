// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    /// <remarks>
    /// Runs in this observer's own non-interleaving turn: only interleaving calls can run between its awaits, and
    /// subscribing is not one of them, so the subscription that was checked is the one the replay starts under.
    /// </remarks>
    public async Task<DefinitionChangeReplay> ReplayForDefinitionChange(DefinitionChangeReplayRequest request)
    {
        await using var admission = await AdmitRehearsalObserverStart();

        // Resolved before the first guard: nothing between the guard's last await and the transition may yield.
        var replayState = (await GetStates()).OfType<Replay>().First();
        try
        {
            if (await WhyNotReplayableFor(request) is { } notReplayable)
            {
                return DefinitionChangeReplayResult(notReplayable, JobId.NotSet, request);
            }

            if (State.RunningState == ObserverRunningState.Replaying &&
                await FindLiveReplayStampedWith(request.ChangeId) is { } existing)
            {
                return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.AlreadyReplayingThisChange, existing, request);
            }

            if (await RemoveReplaysNotStampedWith(request.ChangeId))
            {
                return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.ReplacingEarlierReplay, JobId.NotSet, request);
            }

            return await StartReplayForDefinitionChange(replayState, request);
        }
        catch (ReplayNotSupported refusal)
        {
            logger.DefinitionChangeReplayRefused(refusal.Message);
            return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.Refused, JobId.NotSet, request);
        }
    }

    static DefinitionChangeReplay DefinitionChangeReplayResult(DefinitionChangeReplayOutcome outcome, JobId jobId, DefinitionChangeReplayRequest request) =>
        new(outcome, jobId, request.ChangeId);

    async Task<DefinitionChangeReplayOutcome?> WhyNotReplayableFor(DefinitionChangeReplayRequest request)
    {
        if (IsRetired || _removed)
        {
            return DefinitionChangeReplayOutcome.NotReplayable;
        }

        // Before the replayability guard: a change in replayability is not terminal until the observer has re-subscribed.
        if (!SubscriptionMatches(request))
        {
            return DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch;
        }

        return await CanStartReplay() ? null : DefinitionChangeReplayOutcome.NotReplayable;
    }

    bool SubscriptionMatches(DefinitionChangeReplayRequest request)
    {
        if (!_subscription.IsSubscribed ||
            State.SubscribesToAllEvents != request.SubscribesToAllEvents ||
            _subscription.IsReplayable != request.IsReplayable ||
            Definition.IsReplayable != request.IsReplayable)
        {
            return false;
        }

        if (State.SubscribesToAllEvents)
        {
            return true;
        }

        // Compared by id and delivery: the subscription is for the delivery-specific generations of the definition.
        return Definition.EventTypes.Select(_ => _.Id).ToHashSet().SetEquals(request.EventTypeIds) &&
               Definition.GenerationDelivery == request.GenerationDelivery;
    }

    async Task<JobId?> FindLiveReplayStampedWith(string changeId)
    {
        var now = DateTimeOffset.UtcNow;
        var jobs = await _jobsManager.GetOutstandingJobsOf<IReplayObserver>();
        var job = jobs.FirstOrDefault(job =>
            job.Request is ReplayObserverRequest replay &&
            replay.ObserverKey == _observerKey &&
            replay.DefinitionChangeId == changeId &&
            job.IsLive(now));
        return job?.Id;
    }

    /// <summary>
    /// Stops and deletes every replay job of this observer not stamped with the change.
    /// </summary>
    /// <param name="changeId">The identity of the definition change.</param>
    /// <returns>True if one of them is still draining; false when none is left.</returns>
    /// <remarks>
    /// Stop and delete return while the job's steps drain, and a draining replay ends the observer's replay context
    /// in the sinks when it is removed. A replacement started before then would have its own context ended under it,
    /// so it is not started until the earlier replay has gone. The drain is not awaited here: its steps report to
    /// this observer, which answers one call at a time, so waiting in this turn would wait on itself.
    /// </remarks>
    async Task<bool> RemoveReplaysNotStampedWith(string changeId)
    {
        var stale = (await GetReplaysNotStampedWith(changeId)).Select(job => job.Id).ToArray();
        if (stale.Length == 0)
        {
            return false;
        }

        // Stopped first so a replay for the earlier definition stops writing before it is deleted.
        await Task.WhenAll(stale.Select(_jobsManager.Stop));
        foreach (var job in stale)
        {
            await _jobsManager.Delete(job);
        }

        return (await GetReplaysNotStampedWith(changeId)).Any(job => stale.Contains(job.Id));
    }

    async Task<IEnumerable<JobState>> GetReplaysNotStampedWith(string changeId) =>
        (await _jobsManager.GetOutstandingJobsOf<IReplayObserver>()).Where(job =>
            job.Request is ReplayObserverRequest replay &&
            replay.ObserverKey == _observerKey &&
            replay.DefinitionChangeId != changeId);

    async Task<DefinitionChangeReplay> StartReplayForDefinitionChange(Replay replayState, DefinitionChangeReplayRequest request)
    {
        replayState.DefinitionChangeId = request.ChangeId;
        try
        {
            if (State.RunningState == ObserverRunningState.Replaying)
            {
                // Replaying for another change (or none): enter again in this turn, which replaces that replay.
                Skips.Reset();
                State = await replayState.OnEnter(State);
                RefreshPageWriteLimit();
                if (replayState.StartRefusal is { } refusal)
                {
                    await SettleRefusedReplayStart(refusal);
                    return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.Refused, JobId.NotSet, request);
                }

                await WriteStateAsync();
            }
            else
            {
                Skips.Reset();
                var canReplay = await CanTransitionTo<Replay>();
                await TransitionTo<Replay>();
                if (State.RunningState != ObserverRunningState.Replaying)
                {
                    await ThrowIfReplayStartWasRefused(canReplay);
                    if (canReplay)
                    {
                        logger.ReplayTransitionDidNotTakeEffect();
                    }

                    return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.NotReplayable, JobId.NotSet, request);
                }
            }

            if (replayState.LastStartedJobId == JobId.NotSet)
            {
                // The start failed without a refusal: nothing is replaying for the change, so the caller must not treat it as started.
                logger.DefinitionChangeReplayRefused("no replay job could be started");
                return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.Refused, JobId.NotSet, request);
            }

            var outcome = replayState.FoundReplayForDefinitionChange
                ? DefinitionChangeReplayOutcome.AlreadyReplayingThisChange
                : DefinitionChangeReplayOutcome.Started;
            return DefinitionChangeReplayResult(outcome, replayState.LastStartedJobId, request);
        }
        finally
        {
            replayState.DefinitionChangeId = null;
        }
    }
}
