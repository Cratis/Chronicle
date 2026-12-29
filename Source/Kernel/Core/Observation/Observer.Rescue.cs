// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// Recovers an observer that believes it is observing but is no longer on its appended-events queue. The queue
    /// drops subscriptions behind the observer's back when it spills to catch-up under back-pressure; if the spill's
    /// catch-up trigger never succeeds, the observer is left active and behind with nothing driving it forward, and
    /// nothing else reactivates it because it is kept alive. Recovery re-routes through <see cref="Routing"/>, the
    /// same transition the watchdog already uses for a missing job, which re-evaluates the gap, starts catch-up when
    /// one is needed and re-subscribes on the way back into <see cref="Observing"/>.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Only reached for an observer that is subscribed, active and behind on a relevant event. Being behind on its
    /// own is normal — a live delivery in flight looks exactly the same — so the queue is asked whether it still
    /// holds the subscription, and only its answer distinguishes a stranded observer from a busy one. That question
    /// comes first because it is the one that rules out the common healthy case, leaving the job scan off the path a
    /// busy observer takes. A failed or deferred partition does not prevent repair outside catch-up backoff. An outstanding
    /// retry does: if it finishes between choosing a catch-up start position and reading the exclusions, catch-up can repeat
    /// its delivery. The next watchdog tick can repair the queue once the retry no longer owns work.
    /// </remarks>
    async Task CheckStrandedSubscription()
    {
        if (!await QueueLostSubscription())
        {
            return;
        }

        logger.WatchdogRescuingStrandedObserver(State.NextEventSequenceNumber, _observerId, _observerKey.EventStore, _observerKey.Namespace);
        await TransitionTo<Routing>();
    }

    /// <summary>
    /// Checks whether the appended-events queue no longer holds the subscription of an observer that nothing else is
    /// driving forward.
    /// </summary>
    /// <returns>True when the observer must be re-routed to get its subscription back; otherwise false.</returns>
    /// <remarks>
    /// An observer with a catch-up job preparing or running is re-subscribed when the job concludes. An observer that
    /// is replaying or quarantined is also left alone. These conditions can change while checking the queue or jobs.
    /// The queue is asked first because it rules out the common healthy case without a job scan.
    /// </remarks>
    async Task<bool> QueueLostSubscription()
    {
        if (QueueRepairMustWait())
        {
            return false;
        }

        if (await _appendedEventsQueues.IsSubscribed(_observerKey) || QueueRepairMustWait())
        {
            return false;
        }

        return !await HasRunningCatchupJob(includePartitionRetries: true) && !QueueRepairMustWait();
    }

    /// <summary>
    /// Gets whether the queue repair must wait. A queue rejoin with failed partitions must not supersede the backoff that
    /// settled the last zero-work lap; the watchdog already routes when that deadline expires.
    /// </summary>
    /// <returns>True if the repair must wait, false if not.</returns>
    bool QueueRepairMustWait() =>
        IsQuarantined || State.IsReplaying || State.CatchingUpPartitions.Count > 0 || _isPreparingCatchup ||
        (IsBackingOffCatchUp && Failures.HasFailedPartitions);

    /// <summary>
    /// Recovers an observer left believing it is preparing catch-up when nothing is going to finish that preparation.
    /// <see cref="CatchUp"/> raises the preparing flag before it asks for a catch-up job, and only
    /// <see cref="RegisterCatchingUpPartitions(System.Collections.Generic.IEnumerable{Cratis.Chronicle.Concepts.Keys.Key})"/> - reached exclusively when a brand new job prepares its steps -
    /// lowers it again. Every other outcome of the job request leaves the flag raised for the lifetime of the
    /// activation: the request throws, no job could be started, a stopped job was resumed, or a job was already
    /// running and had prepared its steps long before. A raised flag makes <c language="csharp">Handle</c> drop every live event and
    /// makes <see cref="Observing"/> skip its missed-events check, so an observer left in it never observes anything
    /// again and, being kept alive, is never reactivated out of it.
    /// </summary>
    /// <returns>True if the preparation was cleared, false if there was nothing stranded.</returns>
    /// <remarks>
    /// The absence of a preparing or running catch-up job is what distinguishes a stranded preparation from a genuine
    /// one. The watchdog timer does interleave with <see cref="CaughtUp(Cratis.Choreography.Jobs.JobId, Cratis.Chronicle.Concepts.Events.EventSequenceNumber)"/>, and through it with the <see cref="CatchUp"/>
    /// its routing runs, so a tick can land while a concluded job is being handed over and its successor is not yet
    /// listed. That handover, like any catch-up job acquisition in flight, counts as ownership, as does a catch-up job
    /// that is preparing or running: in each case the flag is doing its job and is left alone. Clearing it inside <see cref="CatchUp"/> instead is not an option: the flag is also what
    /// stops <see cref="Observing"/> from bouncing straight back to <see cref="Routing"/> over the very gap the failed
    /// catch-up was meant to close, which would spin the state machine between the two states. Re-routing through
    /// <see cref="Routing"/> is what makes the retry the job-start path promises actually happen - unconditionally,
    /// even when the observer is no longer subscribed, because leaving it un-routed in that case was itself a second
    /// wedge: the flag came down but nothing carried the observer on to <see cref="Disconnected"/> or wherever routing
    /// would otherwise have taken it.
    /// <para>
    /// Re-routing only ever fixes a <em>transient</em> reason the job could not start. A structural one - the job
    /// subsystem itself being unreachable, for example - turns the fix into a loop with zero forward progress: each
    /// tick clears the flag, routes back through <see cref="Routing"/>, which calls <see cref="CatchUp"/> again,
    /// which fails to start a job again, leaving the flag raised for the next tick to find stranded again. Bounding
    /// the number of consecutive stranded recoveries and quarantining the observer once that bound is exceeded turns
    /// the silent infinite loop into a visible, operator-actionable state instead.
    /// Quarantine is an intentional stop, not a recoverable strand: preparation is left alone until an operator
    /// clears quarantine or a fresh subscription resets it.
    /// </para>
    /// </remarks>
    async Task<bool> CheckStrandedCatchupPreparation()
    {
        var preparation = _catchUpPreparations;
        var ownershipEpoch = _catchUpOwnershipEpoch;
        if (IsQuarantined ||
            OwesRouting ||
            !_isPreparingCatchup ||
            await HasRunningCatchupJob() ||
            !IsStillStranded(preparation, ownershipEpoch))
        {
            return false;
        }

        if (!_subscription.IsSubscribed)
        {
            // Nothing subscribed means nothing was ever going to drive a catch-up forward - route the observer on
            // regardless, so it settles into Disconnected (or wherever routing decides) instead of being left
            // stuck in whatever state it happened to be in when the flag came down.
            logger.WatchdogRescuingStrandedCatchupPreparation(_observerId, _observerKey.EventStore, _observerKey.Namespace);
            await AbandonCatchUpSkipRound(_catchUpSkipRound);
            _isPreparingCatchup = false;
            NotePreparationEnded();
            await TransitionTo<Routing>();
            return true;
        }

        // A late refusal of the stranded job can start a replacement while the configuration is awaited (#7007).
        var config = await configurationProvider.GetFor(_observerKey);
        if (!IsStillStranded(preparation, ownershipEpoch))
        {
            return false;
        }

        logger.WatchdogRescuingStrandedCatchupPreparation(_observerId, _observerKey.EventStore, _observerKey.Namespace);
        await AbandonCatchUpSkipRound(_catchUpSkipRound);
        _isPreparingCatchup = false;
        NotePreparationEnded();
        _catchupRecoveryAttempts++;
        if (_catchupRecoveryAttempts > config.MaxCatchupRecoveryAttempts)
        {
            logger.GivingUpOnCatchupPreparationRecovery(_catchupRecoveryAttempts, config.MaxCatchupRecoveryAttempts);
            await TransitionTo<QuarantinedObserver>();
            return true;
        }

        await TransitionTo<Routing>();
        return true;
    }

    /// <summary>
    /// Gets whether a preparation found stranded is still the current one and nothing has started to drive catch-up since.
    /// </summary>
    /// <param name="preparation">The value of <see cref="_catchUpPreparations"/> when the check began.</param>
    /// <param name="ownershipEpoch">The value of <see cref="_catchUpOwnershipEpoch"/> when the check began.</param>
    /// <returns>True if it can be rescued, false otherwise.</returns>
    bool IsStillStranded(int preparation, int ownershipEpoch) =>
        !IsQuarantined &&
        _isPreparingCatchup &&
        preparation == _catchUpPreparations &&
        ownershipEpoch == _catchUpOwnershipEpoch &&
        !HasCatchupOwnershipInFlight();

    /// <summary>
    /// Brings a quarantined observer back to life when an operator clears the quarantine. The strand counter
    /// resets along with it - the attempts belonged to the world the old subscription lived in, and without the
    /// reset a single further stranded catch-up preparation puts the observer straight back into quarantine
    /// because the counter is already past the bound. If catch-up keeps stranding, the bound quarantines the
    /// observer again.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A subscribed observer runs the same recovery as a fresh subscription: replay evaluation, paused non-replay
    /// job resumption, retries of eligible failed partitions in a separate turn, and in-flight partition catch-up.
    /// An unsubscribed observer follows normal activation routing without resuming jobs or retrying partitions.
    /// </remarks>
    async Task ReviveFromQuarantine()
    {
        if (HoldsCursorAheadOfTail) return;

        if (!await ValidateStoredWebhookTarget()) return;

        if (_subscription.IsSubscribed)
        {
            // A leave requested during quarantine's OnEnter is only scheduled. Resume recovery from the
            // Disconnected entry hook, not from the return of the transition request.
            _recoverSubscriptionAfterQuarantine = true;
            _retryRecoveryAfterQuarantine = true;

            // An operator's clear stays a clear: claim the ending before the subscription-flow leave can
            // relabel the exit as a revival.
            RememberQuarantineEnding(AlertClearedReason.Cleared);
            await LeaveQuarantineForSubscription();
            return;
        }

        _recoverSubscriptionAfterQuarantine = false;
        _isPreparingCatchup = false;
        NotePreparationEnded();
        _catchupRecoveryAttempts = 0;
        await LeaveQuarantineToRouting();
    }

    /// <summary>
    /// Ends the quarantine and routes the observer if it is still quarantined.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task LeaveQuarantineToRouting()
    {
        if (await GetCurrentState() is QuarantinedObserver quarantined)
        {
            await quarantined.LeaveToRouting();
        }
    }

    /// <summary>
    /// Ends the quarantine of an observer that is being subscribed, so that the subscription goes on to do what it
    /// does for any other observer: check for replay, resume stopped jobs, recover failed partitions and catch up.
    /// A fresh subscription is the changed world quarantine was waiting for - the client reconnected, typically a
    /// redeploy or a restart, the very action an operator takes to fix things.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The observer moves straight to <see cref="Disconnected"/>, the state it is in when its client connects. It is
    /// not routed: routing here would act on the observer before the new subscription is in place - entering a replay
    /// or forgetting the partitions catching up - and the subscribe flow routes it anyway, through
    /// <see cref="CatchingUpInFlight"/>.
    /// </remarks>
    async Task LeaveQuarantineForSubscription()
    {
        if (await GetCurrentState() is not QuarantinedObserver quarantined)
        {
            return;
        }

        _isPreparingCatchup = false;
        NotePreparationEnded();
        _catchupRecoveryAttempts = 0;

        // Only a leave the subscription flow itself initiated is a revival; an operator's clear has already
        // claimed its ending.
        if (_quarantineEpisodeId is { } episode && !_alertEndings.ContainsKey(new(episode)))
        {
            RememberQuarantineEnding(AlertClearedReason.Revived);
        }

        await quarantined.LeaveForSubscription();
    }
}
