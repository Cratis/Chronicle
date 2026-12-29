// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Helpers;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    static readonly SingleFlight<(IGrainFactory GrainFactory, EventStoreName EventStore, EventStoreNamespaceName Namespace, EventSequenceId EventSequenceId), EventSequenceNumber> _tailLookups = new();

    /// <summary>
    /// Gets the number of consecutive stranded catch-up preparations the watchdog has recovered. This property is for testing purposes only.
    /// </summary>
    internal int CatchupRecoveryAttempts => _catchupRecoveryAttempts;

    /// <summary>
    /// Sets the consecutive catch-up recovery attempts. This method is for testing purposes only.
    /// </summary>
    /// <param name="attempts">The number of attempts.</param>
    internal void SetCatchupRecoveryAttemptsForTesting(int attempts) => _catchupRecoveryAttempts = attempts;

    /// <summary>
    /// Runs all watchdog checks immediately. This method is for testing purposes only.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    internal Task RunWatchdogAsync() => Watchdog();

    void RegisterWithSupervisor(int intervalInSeconds)
    {
        if (supervisor is null)
        {
            return;
        }

        // The supervisor runs on its own thread, so it calls the observer through its reference: that is what puts the
        // duty in a turn of the activation, the way the grain timer it replaces did.
        var self = GrainFactory.GetGrain<IObserver>(this.GetPrimaryKeyString());
        supervisor.Register(
            _observerKeyText,
            TimeSpan.FromSeconds(intervalInSeconds),
            async () =>
            {
                await self.CheckHealth();
                return null;
            },
            self.VerifyLiveSubscriptionAfterDeparture);
    }

    void UnregisterFromSupervisor() => supervisor?.Unregister(_observerKeyText);

    async Task Watchdog()
    {
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        KeepWhileOwed();
        await SettleStaleRecord();
        await LookForAReplayWaitingForASubscriber();
        if (ReleaseWhenIdle()) return;
        if (!_observerExists || _removed || IsRetired)
        {
            await ReconcileAlertsIfNeeded();
            return;
        }

        if (await RelinquishOwnershipNowIfMoved()) return;
        ArmOwedWake();

        if (_webhookProbe is not null || _armWebhookProbe) await ReconcileWebhookProbe();
        var wasHeldByClient = IsHeldByClient;
        await CheckConnectedClient();

        // A client found gone is recorded as seen now, which is at most a watchdog interval after it was; one still there only refreshes.
        if (wasHeldByClient) await RecordSeenByClient(force: !IsHeldByClient);
        if (!await RecoverIfStuck()) await NudgeStalledJobs();
        await RepairOwnerlessReplays(CancellationToken.None);
        await RecheckUnconfirmedReplayStarts();
        await RetryQueuedPartitionReplayStarts();
        await FlushDebouncedProgressState();
        await ReconcileAlertsIfNeeded();
        await ReleaseWhenDormant();
    }

    /// <summary>
    /// Runs the recovery checks, stopping at the first one that acts on the observer.
    /// </summary>
    /// <returns>True when a check recovered the observer; otherwise false.</returns>
    /// <remarks>
    /// Every check here recovers by re-routing the observer, and routing re-evaluates everything the later checks
    /// look at - including starting a fresh catch-up. Running on past the first recovery therefore reads the
    /// aftermath of that recovery as a second fault: a re-route whose catch-up job could not be started leaves the
    /// observer preparing catch-up, which the very next check treats as stranded and recovers again, doubling the
    /// catch-up attempts and the queue unsubscribe/subscribe cycles in a single tick. One tick, one recovery; the
    /// next tick re-evaluates from a settled state.
    /// </remarks>
    async Task<bool> RecoverIfStuck()
    {
        if (await RecoveredBySettlingChecks())
        {
            return true;
        }

        if (await CheckNextSequenceNumber())
        {
            await CheckStrandedSubscription();
        }

        return false;
    }

    async Task<bool> RecoveredBySettlingChecks() =>
        await CheckDeferredRouting() || await CheckTerminalCatchUp() || await CheckCatchUpBackoffElapsed() || await CheckOwedRecoveryAfterQuarantine() || await CheckJobTasks() || await CheckStrandedCatchupPreparation() || await CheckOwedMissedEvents();

    async Task<bool> IsWaitingForEventLookupRetry() =>
        !IsQuarantined && _subscription.IsSubscribed && await GetCurrentState() is Routing routing &&
        (routing.NextEventLookupFailed || (routing.EventLookupThrew && !_retryRecoveryAfterQuarantine && !_isPreparingCatchup));

    /// <summary>
    /// Routes the observer again once the backoff after catch-up jobs that produced no work has elapsed.
    /// </summary>
    /// <returns>True if the watchdog acted on the observer, false otherwise.</returns>
    async Task<bool> CheckCatchUpBackoffElapsed()
    {
        if (_catchUpBackoffUntil == default || IsBackingOffCatchUp || IsQuarantined || await GetCurrentState() is not Observing)
        {
            return false;
        }

        _catchUpBackoffUntil = default;
        logger.CatchUpBackoffElapsed();
        await TransitionTo<Routing>();
        return true;
    }

    /// <summary>
    /// Repeats the check for missed events when it could not be answered on entering <see cref="Observing"/>.
    /// </summary>
    /// <returns>True if events were missed and the observer was routed, false otherwise.</returns>
    /// <remarks>
    /// The queue still holds the subscription, so the check for a stranded one does not find an event appended before it (#7007).
    /// A lookup that keeps failing never routes; the check stays owed and is repeated once per tick.
    /// </remarks>
    async Task<bool> CheckOwedMissedEvents()
    {
        if (!CanCheckOwedMissedEvents() || await GetCurrentState() is not Observing { MissedEventsCheckOwed: true } observing)
        {
            return false;
        }

        try
        {
            if (!await observing.HasMissedEvents(State, _subscription)) return false;
        }
        catch (Exception ex)
        {
            logger.WatchdogMissedEventsCheckFailed(ex);
            return false;
        }

        // The state may have been left, or something else may have started to drive the observer, while the lookup was awaited.
        // Either way the position is evaluated again on the way back into observing.
        if (!CanCheckOwedMissedEvents() || await GetCurrentState() != observing) return false;

        await TransitionTo<Routing>();
        return true;
    }

    /// <summary>
    /// Gets whether nothing else is driving the observer past the events an owed check looks for.
    /// </summary>
    /// <returns>True if the check can run, false if it has to wait.</returns>
    bool CanCheckOwedMissedEvents() =>
        !IsQuarantined &&
        _subscription.IsSubscribed &&
        !State.IsReplaying &&
        State.CatchingUpPartitions.Count == 0 &&
        !_isPreparingCatchup &&
        !IsBackingOffCatchUp &&
        !IsWalkingEveryPartition &&
        !HasCatchupOwnershipInFlight() &&
        !IsResumingFromDormancy &&
        !HasLiveHandoff &&
        _liveDeliveriesInFlight == 0;

    async Task<bool> CheckDeferredRouting()
    {
        if (!await IsWaitingForEventLookupRetry())
        {
            return false;
        }

        logger.WatchdogRetryingEventLookup(State.NextEventSequenceNumber);
        try
        {
            await TransitionTo<Routing>();
        }
        catch (Exception ex)
        {
            if (!await IsWaitingForEventLookupRetry()) throw;

            // The next tick tries again. Nothing was recovered, so a stalled job still has to be resumed in this one.
            logger.WatchdogRetryingEventLookupFailed(ex);
            await NudgeStalledJobs();
        }

        return true;
    }

    /// <summary>
    /// Retries a recovery owed after a quarantine ended that never reached a settled state.
    /// </summary>
    /// <returns>True if the watchdog acted on the observer, false if there was nothing owed.</returns>
    /// <remarks>
    /// Clearing the quarantine of a subscribed observer, or a subscription arriving while quarantine entry was still
    /// running, owes the observer the recovery a fresh subscription runs. When that recovery fails, or persisting a
    /// transition it scheduled fails, the observer is left disconnected - or stranded in a transient state - and no
    /// longer quarantined. Once the alert reconciliation persists that, nothing shows an operator that clearing again
    /// would help, so the watchdog retries the recovery itself. A failure that retrying cannot fix would turn that
    /// into a silent loop, so the attempts are bounded the same way stranded catch-up preparation is, and the observer
    /// is quarantined again once the bound is exceeded - visible and actionable rather than silently stopped.
    /// </remarks>
    async Task<bool> CheckOwedRecoveryAfterQuarantine()
    {
        if (!CanRetryOwedRecovery() || await GetCurrentState() is not (Disconnected or Routing or CatchingUpInFlight))
        {
            return false;
        }

        var config = await configurationProvider.GetFor(_observerKey);
        if (!CanRetryOwedRecovery())
        {
            return false;
        }

        _owedRecoveryAttempts++;
        if (_owedRecoveryAttempts > config.MaxCatchupRecoveryAttempts)
        {
            logger.GivingUpOnRecoveryAfterQuarantine(_owedRecoveryAttempts, config.MaxCatchupRecoveryAttempts);
            await QuarantineUnrecoverableSubscription();
            return true;
        }

        logger.WatchdogRetryingRecoveryAfterQuarantine(_owedRecoveryAttempts, config.MaxCatchupRecoveryAttempts);
        try
        {
            await RetryRecoveryAfterQuarantine();
        }
        catch (Exception ex)
        {
            // The recovery stays owed and the attempt counted, so the next tick retries it or gives up on it.
            logger.RetryingRecoveryAfterQuarantineFailed(ex);
        }

        return true;
    }

    /// <summary>
    /// Gets whether a recovery owed after quarantine can be retried by the watchdog right now.
    /// </summary>
    /// <returns>True if it is owed and nothing is already recovering the subscription, false if not.</returns>
    bool CanRetryOwedRecovery() =>
        _retryRecoveryAfterQuarantine &&
        _recoveriesInProgress == 0 &&
        !IsQuarantined &&
        _subscription.IsSubscribed;

    async Task QuarantineUnrecoverableSubscription()
    {
        // Only Disconnected may give up on the recovery. A stranded transient state moves there first, without
        // recovering again on the way.
        _recoverSubscriptionAfterQuarantine = false;
        if (await GetCurrentState() is not Disconnected)
        {
            await TransitionTo<Disconnected>();
        }

        if (await GetCurrentState() is Disconnected disconnected)
        {
            await disconnected.QuarantineUnrecoverableSubscription();
        }
    }

    async Task CheckConnectedClient()
    {
        if (!_subscription.IsSubscribed || Definition.Owner != ObserverOwner.Client)
        {
            return;
        }

        // Clients are tracked on the silo terminating their connection, which is not necessarily the silo their
        // target names, because the streams of a client's observers reach whichever silo the load balancer picks.
        // The target's silo is looked at first and the others after it (#5665). If the silo that terminated the
        // connection is gone, the placement director gives a fresh, empty activation that correctly reports the
        // client as disconnected.
        if (_subscription.Targets.Count > 0)
        {
            foreach (var target in _subscription.Targets.ToArray())
            {
                if (await ConnectedClientsLocator.Find(GrainFactory, target.SiloAddress, target.ConnectedClient!.ConnectionId) is null)
                {
                    logger.WatchdogClientInstanceDisconnected(target.ConnectedClient.ConnectionId);
                    RemoveSubscriberTarget(target);
                }
            }

            if (_subscription.Targets.Count == 0)
            {
                await PromoteSupersededRegistrationOrUnsubscribe();
            }

            return;
        }

        if (_subscription.Arguments is not ConnectedClient connectedClient)
        {
            return;
        }

        if (await ConnectedClientsLocator.Find(GrainFactory, _subscription.SiloAddress, connectedClient.ConnectionId) is null)
        {
            logger.WatchdogClientDisconnected(connectedClient.ConnectionId, _observerId, _observerKey.EventStore, _observerKey.Namespace);
            await PromoteSupersededRegistrationOrUnsubscribe();
        }
    }

    /// <summary>
    /// Re-routes an observer whose progress depends on a job that is no longer there.
    /// </summary>
    /// <returns>True if the observer was re-routed, false if it was left alone.</returns>
    async Task<bool> CheckJobTasks()
    {
        if (IsQuarantined || !_subscription.IsSubscribed)
        {
            return false;
        }

        if (!State.IsReplaying)
        {
            _replayRestarts.Reset();
        }

        // Routing defers an explicitly typed replay with no event types, so a deferred replay owns no job yet.
        // An observer already in Replay can still own one, so a missing job is recovered through Routing.
        if (State.IsReplaying &&
            (_subscription.EventTypes.Count > 0 || State.SubscribesToAllEvents || State.RunningState == ObserverRunningState.Replaying))
        {
            if (HasRequestedReplayWaiting)
            {
                await CheckWaitingReplay();
                return true;
            }

            // Removing jobs still drain and own their work (#5378).
            var replayJobs = await _jobsManager.GetOutstandingJobsOf<IReplayObserver>();
            if (IsQuarantined)
            {
                return false;
            }

            var now = DateTimeOffset.UtcNow;
            var hasRunningReplayJob = replayJobs.Any(job =>
                job.Request is ReplayObserverRequest req &&
                req.ObserverKey == _observerKey &&
                job.IsLive(now));

            if (!hasRunningReplayJob && _replayRestarts.IsDue(StalledJobsTimeProvider.GetUtcNow()))
            {
                await HoldReplayBackAfterFailedReplays();
                if (IsQuarantined)
                {
                    return false;
                }
            }

            if (hasRunningReplayJob)
            {
                _replayRestarts.Reset();
            }
            else if (_replayRestarts.IsDue(StalledJobsTimeProvider.GetUtcNow()))
            {
                // Each restart starts a new replay job. A replay that keeps failing must not be restarted on every tick,
                // so the next restart is held back by a growing delay (#5667).
                logger.WatchdogReplayJobMissing(_observerId, _observerKey.EventStore, _observerKey.Namespace);
                var attempt = _replayRestarts.Record(StalledJobsTimeProvider.GetUtcNow());
                if (attempt > 1)
                {
                    logger.WatchdogRestartingReplayWithBackoff(attempt, _replayRestarts.NextDelay);
                }

                await TransitionTo<Routing>();
                return true;
            }
        }

        if (IsWalkingEveryPartition || State.CatchingUpPartitions.Count > 0)
        {
            var hasRunningCatchupJob = await HasOwnerForCatchUpHolds();
            if (IsQuarantined || hasRunningCatchupJob)
            {
                return false;
            }

            logger.WatchdogCatchupJobMissing(_observerId, _observerKey.EventStore, _observerKey.Namespace);
            await TransitionTo<Routing>();
            return true;
        }

        return false;
    }

    async Task<bool> HasOwnerForCatchUpHolds() => IsWalkingEveryPartition
        ? HasCatchupOwnershipInFlight() || await HasOutstandingCatchUpWalk()
        : await HasRunningCatchupJob();

    async Task<bool> HasRunningCatchupJob(bool includePartitionRetries = false)
    {
        // A concluded job being handed over, or a catch-up job still being acquired, owns catch-up although nothing
        // listed does yet: the concluded job is excluded and its successor is not started. CaughtUp interleaves with the
        // watchdog, so a tick can land in that window; rescuing there clears a flag the handover still needs and counts
        // a recovery towards quarantine for a strand that never happened.
        if (HasCatchupOwnershipInFlight())
        {
            return true;
        }

        // A concluded job stays listed until it is finalized but owns nothing; counting it would keep a failed
        // replacement from ever being rescued while that finalization is slow or failed.
        var ownershipEpochBeforeLookup = _catchUpOwnershipEpoch;

        // Partition jobs also own their holds, including while draining (#5379/#5378).
        var catchupJobs = await _jobsManager.GetOutstandingJobs();

        // CaughtUp can begin a handover while the lookup is awaited, so ownership must be checked again. It can also
        // begin and finish there - successor started, nothing left in flight - and then the listing predates the
        // successor, so it cannot say who owns catch-up now. A changed epoch tells.
        if (HasCatchupOwnershipInFlight() || _catchUpOwnershipEpoch != ownershipEpochBeforeLookup)
        {
            return true;
        }

        var now = DateTimeOffset.UtcNow;
        var ownedPartitions = catchupJobs.PartitionsHeldBy<CatchUpObserverPartitionRequest>(_observerKey, now, State);
        return catchupJobs.Any(job => OwnsCatchUpOrRetry(job, includePartitionRetries, now)) || AreAllHeldPartitionsOwned(ownedPartitions);
    }

    bool OwnsCatchUpOrRetry(JobState job, bool includePartitionRetries, DateTimeOffset now) =>
        job.Request is IObserverJobRequest request && request.ObserverKey == _observerKey && job.IsLive(now) &&
        request switch
        {
            CatchUpObserverRequest => !_concludedCatchUpJobs.Contains(job.Id),
            RetryFailedPartitionRequest => includePartitionRetries,
            _ => false
        };

    /// <summary>
    /// Gets whether every held catch-up partition is owned by its own job. An empty set of holds is not ownership.
    /// </summary>
    /// <param name="ownedPartitions">The partitions owned by outstanding partition jobs.</param>
    /// <returns>True if there are holds and every one is owned.</returns>
    bool AreAllHeldPartitionsOwned(ISet<Key> ownedPartitions) =>
        State.CatchingUpPartitions.Count > 0 && State.CatchingUpPartitions.All(ownedPartitions.Contains);

    bool HasCatchupOwnershipInFlight() => _catchUpHandoversInFlight > 0 || _pendingCatchUpAcquisition is not null;

    /// <summary>
    /// Gets the tail of the observer's event sequence, sharing the lookup with the other observers of the same event
    /// sequence on this silo that ask while it runs.
    /// </summary>
    /// <returns>The tail <see cref="EventSequenceNumber"/>.</returns>
    /// <remarks>
    /// Every observer of an event sequence asks the same question on each watchdog tick. Nothing is cached, so the
    /// answer is never older than one grain call.
    /// </remarks>
    Task<EventSequenceNumber> GetTailForWatchdog() =>
        _tailLookups.Run((GrainFactory, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId), _eventSequence.GetTailSequenceNumber);

    async Task<bool> CheckNextSequenceNumber()
    {
        if (FindLagIneligibility() is { } ineligible)
        {
            RecordLagIneligibility(ineligible);
            return false;
        }

        if (!State.NextEventSequenceNumber.IsActualValue)
        {
            RecordLagIneligibility(ObserverLagCause.UnknownState);
            return false;
        }

        var tailSequenceNumber = await GetTailForWatchdog();
        if (!tailSequenceNumber.IsActualValue)
        {
            RecordLagTailUnavailable();
            return false;
        }

        var shouldUpdateTailEventSequenceNumber =
            !State.TailEventSequenceNumber.IsActualValue ||
            State.TailEventSequenceNumber < tailSequenceNumber;

        if (State.NextEventSequenceNumber > tailSequenceNumber)
        {
            if (shouldUpdateTailEventSequenceNumber)
            {
                State = State with { TailEventSequenceNumber = tailSequenceNumber };
                await WriteStateAsync();
            }

            RecordLagReading(tailSequenceNumber, ObserverLagRelevance.None);
            return false;
        }

        var relevance = await CheckForRelevantEvents(tailSequenceNumber);
        RecordLagReading(tailSequenceNumber, relevance);
        if (relevance.Kind != ObserverLagRelevanceKind.Pending)
        {
            return false;
        }

        if (shouldUpdateTailEventSequenceNumber)
        {
            State = State with { TailEventSequenceNumber = tailSequenceNumber };
            await WriteStateAsync();
        }

        return true;
    }

    async Task<ObserverLagRelevance> CheckForRelevantEvents(EventSequenceNumber tailSequenceNumber)
    {
        var cursor = State.NextEventSequenceNumber;
        var subscription = _subscription;
        var nextEventResult = await _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(cursor, subscription.EventTypes.ToList());

        // An interleaving catch-up can move the cursor or replace the subscription while the probe is in flight.
        if (ProbeContextChanged(cursor, subscription))
        {
            return ObserverLagRelevance.Unknown;
        }

        if (nextEventResult.TryGetError(out var error) && error != GetSequenceNumberError.NotFound)
        {
            logger.WatchdogNextEventLookupFailed(State.NextEventSequenceNumber, error);
            return ObserverLagRelevance.Unknown;
        }

        var relevantPosition = nextEventResult.Match(num => num, _ => EventSequenceNumber.Unavailable);
        if (!relevantPosition.IsActualValue)
        {
            await FastForwardWatchdogCursor(tailSequenceNumber);
            return ObserverLagRelevance.None;
        }

        return ObserverLagRelevance.Pending(relevantPosition);
    }

    bool ProbeContextChanged(EventSequenceNumber cursor, ObserverSubscription subscription) =>
        State.NextEventSequenceNumber != cursor || !ReferenceEquals(_subscription, subscription);

    Task FastForwardWatchdogCursor(EventSequenceNumber tail)
    {
        logger.WatchdogFastForwardingNextEventSequenceNumber(State.NextEventSequenceNumber, tail);
        State = State with { NextEventSequenceNumber = tail.Next(), TailEventSequenceNumber = tail };
        return WriteStateAsync();
    }
}
