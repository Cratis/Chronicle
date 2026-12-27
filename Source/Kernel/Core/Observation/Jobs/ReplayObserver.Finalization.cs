// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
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

    /// <summary>
    /// Gets a value indicating whether the job had no steps, so it completes without having begun the replay on any silo.
    /// </summary>
    /// <remarks>
    /// Only a reducer that replays a step per partition can have no steps, when no partition has any of its events. Its read
    /// model is still rebuilt, as an empty one: what an earlier definition or replay left in it does not fit an observer that
    /// continues from the first event.
    /// </remarks>
    bool NeverBeganReplay => Request.ObserverType == ObserverType.Reducer &&
        State.Progress.TotalSteps == 0 &&
        !State.StatusChanges.Any(change => change.Status is JobStatus.StartingSteps or JobStatus.Running);

    static bool MayTryAgain(int attempt, long started) =>
        attempt < MaximumFinalizationAttempts && Stopwatch.GetElapsedTime(started) < _finalizationBudget;

    async Task<ReplayEnding> EndCompletedReplay(bool promote)
    {
        await EnsureReplaySupported();
        if (!ReleasesAbandonedReplayAtRetainedCursor)
        {
            return await EndReactorReplay(promote);
        }

        if (promote && NeverBeganReplay)
        {
            // Nothing is promoted yet, so if this fails the job fails and the observer's watchdog starts a new replay.
            await OnBeforeStartingJobSteps();
            _gauge.Release();
        }

        var started = Stopwatch.GetTimestamp();
        var promotion = promote ? await TryPromote(started) : ReplayEnding.Abandoned;
        if (promotion is ReplayEnding.Finalized or ReplayEnding.Replaced)
        {
            return promotion;
        }

        var ending = await AbandonOrHold(started);
        if (ending == ReplayEnding.Replaced)
        {
            return ending;
        }

        // A rebuilt read model may be live already, from this replay or an earlier one. From the earlier position the observer would
        // then add to it, and count in it, what that replay already did. A new replay is right whichever read model is in place.
        var unconfirmed = promotion == ReplayEnding.Unconfirmed
            ? ReplayCouldNotBeEnded.PromotionNotConfirmed(_lastFinalizationFailure)
            : await HoldForEarlierReplays(_lastFinalizationFailure ?? _hold?.InnerException);
        if (unconfirmed is not null)
        {
            logger.UnconfirmedReplayKeptReplaying(unconfirmed, Request.ObserverKey.ObserverId);
            _hold = unconfirmed;
            return ReplayEnding.Held;
        }

        if (promote && ending == ReplayEnding.Abandoned)
        {
            logger.ReplayNotPromoted(Request.ObserverKey.ObserverId);
            await RecommendReplay();
        }

        return ending;
    }

    /// <summary>
    /// Gets why the observer cannot continue from its earlier position, when a read model an earlier replay rebuilt may be live.
    /// </summary>
    /// <param name="failure">The last failure to end this replay, if there was one.</param>
    /// <returns>The reason, or null if no earlier replay left its outcome open.</returns>
    async Task<ReplayCouldNotBeEnded?> HoldForEarlierReplays(Exception? failure)
    {
        try
        {
            var stored = await storage.GetEventStore(Request.ObserverKey.EventStore).GetNamespace(Request.ObserverKey.Namespace).Jobs
                .GetJobsOf<IReplayObserver>(JobStatus.Failed);
            if (stored.TryGetResult(out var jobs))
            {
                return FailedReplays.MayHaveLeftTheirReadModelLive(jobs, Request.ObserverKey)
                    ? ReplayCouldNotBeEnded.EarlierPromotionNotConfirmed(failure)
                    : null;
            }

            stored.TryGetException(out var unread);
            return ReplayCouldNotBeEnded.EarlierReplaysNotRead(unread);
        }
        catch (Exception unread)
        {
            return ReplayCouldNotBeEnded.EarlierReplaysNotRead(unread);
        }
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
                logger.ReplayEndAttemptFailed(exception, Request.ObserverKey.ObserverId);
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
                logger.ReplayEndAttemptFailed(exception, Request.ObserverKey.ObserverId);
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
