// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Ends a completed replay: promotes what it rebuilt, or gives it up so the observer continues from its earlier position.
/// </content>
public partial class ReplayObserver
{
    /// <summary>
    /// The number of times a replay is promoted or abandoned on every silo before giving up.
    /// </summary>
    internal const int MaximumFinalizationAttempts = 3;

    // Steps wait for this job, so new attempts stop well before the grain response timeout.
    static readonly TimeSpan _finalizationBudget = TimeSpan.FromSeconds(10);

    enum ReplayEnding
    {
        Finalized = 0,
        NotFinalized = 1,
        Abandoned = 2,
        Held = 3,
        Replaced = 4
    }

    async Task<ReplayEnding> EndCompletedReplay(bool promote)
    {
        await EnsureReplaySupported();
        if (!ReleasesAbandonedReplayAtRetainedCursor)
        {
            return await EndReactorReplay(promote);
        }

        var started = Stopwatch.GetTimestamp();
        if (promote)
        {
            var ending = await TryPromote(started);
            if (ending != ReplayEnding.Abandoned)
            {
                return ending;
            }
        }

        var abandoned = await AbandonOrHold(started);
        if (promote && abandoned == ReplayEnding.Abandoned)
        {
            logger.ReplayNotPromoted(Request.ObserverKey.ObserverId);
            await RecommendReplay();
        }

        return abandoned;
    }

    async Task<ReplayEnding> EndReactorReplay(bool promote)
    {
        try
        {
            await EndOrAbandon(promote);
            return ReplayEnding.Finalized;
        }
        catch (Exception exception) when (exception is not ReplayNotSupported)
        {
            logger.ReplayFinalizationFailed(exception);
            return ReplayEnding.NotFinalized;
        }
    }

    async Task<ReplayEnding> TryPromote(long started)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await EndOrAbandon(promote: true);
                return ReplayEnding.Finalized;
            }
            catch (ReplayAbandoned exception)
            {
                logger.ReplayAbandonedAfterFailedFlush(exception);
                return ReplayEnding.Abandoned;
            }
            catch (Exception exception) when (exception is not ReplayNotSupported)
            {
                // Also when no silo has the replay context any more. That does not prove the replay was promoted: a silo running
                // an earlier version drops the context while another one is still promoting. Handling events twice is the safe side.
                logger.ReplayFinalizationFailed(exception);
                if (!MayTryAgain(attempt, started))
                {
                    return ReplayEnding.Abandoned;
                }
            }

            await Task.Delay(NotificationRetryDelay / 4);
            if (IsReplacedIn(await ObserverStateForFence()))
            {
                return ReplayEnding.Replaced;
            }
        }
    }

    // Also after ReplayAbandoned: that exception does not tell whether every silo left the replay, and abandoning twice is safe.
    async Task<ReplayEnding> AbandonOrHold(long started)
    {
        for (var attempt = 1; ; attempt++)
        {
            if (IsReplacedIn(await ObserverStateForFence()))
            {
                return ReplayEnding.Replaced;
            }

            try
            {
                await EndOrAbandon(promote: false);
                return ReplayEnding.Abandoned;
            }
            catch (Exception exception)
            {
                logger.ReplayFinalizationFailed(exception);
                if (!MayTryAgain(attempt, started))
                {
                    logger.UnfinishedReplayKeptReplaying(Request.ObserverKey.ObserverId);
                    return ReplayEnding.Held;
                }
            }

            await Task.Delay(NotificationRetryDelay / 4);
        }
    }

    static bool MayTryAgain(int attempt, long started) =>
        attempt < MaximumFinalizationAttempts && Stopwatch.GetElapsedTime(started) < _finalizationBudget;

    async Task RecommendReplay()
    {
        try
        {
            await GrainFactory.GetRecommendationsManager(new EventStoreAndNamespace(Request.ObserverKey.EventStore, Request.ObserverKey.Namespace))
                .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
                    "Chronicle could not confirm that the read model a replay rebuilt was put in place, so the observer continues from its position before the replay. Replay the observer again once the cause is fixed.",
                    new()
                    {
                        ObserverId = Request.ObserverKey.ObserverId,
                        ObserverKey = Request.ObserverKey,
                        ObserverType = Request.ObserverType,
                        ChangeId = "replay-not-promoted"
                    });
        }
        catch (Exception exception)
        {
            logger.CouldNotRecommendReplay(exception, Request.ObserverKey.ObserverId);
        }
    }
}
