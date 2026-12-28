// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Represents an implementation of <see cref="IReplayCandidateRecommendation"/>.
/// </summary>
public class ReplayCandidateRecommendation : Recommendation<ReplayCandidateRequest>, IReplayCandidateRecommendation
{
    /// <inheritdoc/>
    protected override async Task OnPerform(ReplayCandidateRequest request)
    {
        var observer = GrainFactory.GetGrain<IObserver>(request.ObserverKey);
        if (await Replay(observer) != JobId.NotSet)
        {
            return;
        }

        // A replay can be stored as pending without a job; it then runs without being asked for again.
        var state = await observer.GetState();
        var isRetired = state.AlertDisposition == AlertDisposition.Retired;
        if (state.IsReplaying && !isRetired)
        {
            return;
        }

        throw new RecommendationNotPerformed(await GetReasonForNotStarting(observer, request.ObserverKey, state, isRetired));
    }

    static async Task<JobId> Replay(IObserver observer)
    {
        try
        {
            return await observer.Replay();
        }
        catch (ReplayNotSupported exception)
        {
            throw new RecommendationNotPerformed($"{exception.Message} The recommendation is kept.");
        }
    }

    static async Task<string> GetReasonForNotStarting(IObserver observer, ObserverKey key, ObserverState state, bool isRetired)
    {
        if (isRetired)
        {
            return $"The replay was not started because observer '{key.ObserverId}' is retired. The recommendation is kept. Ignore it if the replay is no longer needed.";
        }

        if (state.RunningState == ObserverRunningState.Quarantined)
        {
            return $"The replay was not started because observer '{key.ObserverId}' is quarantined. Clear the quarantine and perform the recommendation again.";
        }

        if (!await observer.IsSubscribed())
        {
            return $"The replay was not started because observer '{key.ObserverId}' is not subscribed in namespace '{key.Namespace}'. If it runs in a client, connect the client and perform the recommendation again.";
        }

        return $"The replay was not started for observer '{key.ObserverId}'. The recommendation is kept. Check that the observer can be replayed, or ignore the recommendation.";
    }
}
