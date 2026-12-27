// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Ends a completed replay: promotes what it rebuilt, or gives it up. The observer continues from its earlier position only
/// when nothing can have been promoted; otherwise it is held for a new replay.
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
        Replaced = 4,

        /// <summary>A promotion was started and its outcome is not known.</summary>
        Unconfirmed = 5
    }

    Exception? _lastFinalizationFailure;
    ReplayCouldNotBeEnded? _hold;

    static bool MayTryAgain(int attempt, long started) =>
        attempt < MaximumFinalizationAttempts && Stopwatch.GetElapsedTime(started) < _finalizationBudget;

    async Task<ReplayEnding> EndCompletedReplay(bool promote)
    {
        await EnsureReplaySupported();
        if (!ReleasesAbandonedReplayAtRetainedCursor)
        {
            return await EndReactorReplay(promote);
        }

        var started = Stopwatch.GetTimestamp();
        var promotion = promote ? await TryPromote(started) : ReplayEnding.Abandoned;
        if (promotion is ReplayEnding.Finalized or ReplayEnding.Replaced)
        {
            return promotion;
        }

        var ending = await AbandonOrHold(started);
        if (!promote || ending != ReplayEnding.Abandoned)
        {
            return ending;
        }

        if (promotion == ReplayEnding.Unconfirmed)
        {
            // The rebuilt read model may be live already. From the earlier position the observer would then add to it, and count
            // in it, what the replay already did. A new replay is right whichever read model is in place.
            logger.UnconfirmedReplayKeptReplaying(Request.ObserverKey.ObserverId);
            _hold = ReplayCouldNotBeEnded.PromotionNotConfirmed(_lastFinalizationFailure);
            return ReplayEnding.Held;
        }

        logger.ReplayNotPromoted(Request.ObserverKey.ObserverId);
        await RecommendReplay();
        return ending;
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
                // Every silo flushes before any of them promotes, so this attempt promoted nothing. An earlier one can have.
                _lastFinalizationFailure = exception;
                logger.ReplayAbandonedAfterFailedFlush(exception);
                return attempt == 1 ? ReplayEnding.Abandoned : ReplayEnding.Unconfirmed;
            }
            catch (Exception exception) when (exception is not ReplayNotSupported)
            {
                // Also when no silo has the replay context any more. That does not prove the replay was promoted: a silo running
                // an earlier version drops the context while another one is still promoting.
                _lastFinalizationFailure = exception;
                logger.ReplayFinalizationFailed(exception);
                if (!MayTryAgain(attempt, started))
                {
                    return ReplayEnding.Unconfirmed;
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
                    _hold = ReplayCouldNotBeEnded.NotEndedOnEverySilo(exception);
                    return ReplayEnding.Held;
                }
            }

            await Task.Delay(NotificationRetryDelay / 4);
        }
    }

    async Task RecommendReplay()
    {
        try
        {
            await GrainFactory.GetRecommendationsManager(new EventStoreAndNamespace(Request.ObserverKey.EventStore, Request.ObserverKey.Namespace))
                .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
                    "The read model a replay rebuilt could not be completed and was not put in place, so the observer continues from its position before the replay. Replay the observer again once the cause is fixed.",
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
