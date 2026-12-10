// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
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
        // Resolved before the first guard: nothing between the guard's last await and the transition may yield.
        var replayState = (await GetStates()).OfType<Replay>().First();
        try
        {
            if (!await CanStartReplay())
            {
                return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.NotReplayable, JobId.NotSet, request);
            }

            if (!SubscriptionMatches(request))
            {
                return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch, JobId.NotSet, request);
            }

            if (State.RunningState == ObserverRunningState.Replaying &&
                await FindLiveReplayStampedWith(request.ChangeId) is { } existing)
            {
                return DefinitionChangeReplayResult(DefinitionChangeReplayOutcome.AlreadyReplayingThisChange, existing, request);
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

    bool SubscriptionMatches(DefinitionChangeReplayRequest request)
    {
        if (!_subscription.IsSubscribed || State.SubscribesToAllEvents != request.SubscribesToAllEvents)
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
