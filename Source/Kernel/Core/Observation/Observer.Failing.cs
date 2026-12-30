// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// The shortest period Orleans accepts for a reminder by default.
    /// </summary>
    static readonly TimeSpan _minimumRetryReminderPeriod = TimeSpan.FromMinutes(1);

    bool _partitionFailureQuarantinePending;

    /// <inheritdoc/>
    public Task PartitionFailed(
        Key partition,
        EventSequenceNumber sequenceNumber,
        IEnumerable<string> exceptionMessages,
        string exceptionStackTrace,
        FailureKind kind = FailureKind.Unknown,
        FailedPartitionId? episodeId = null,
        Guid? deferralId = null,
        WebhookDeliveryFailurePolicy failurePolicy = WebhookDeliveryFailurePolicy.Retry) =>
        RecordPartitionFailure(partition, sequenceNumber, exceptionMessages, exceptionStackTrace, kind, episodeId, deferralId, new(failurePolicy));

    /// <inheritdoc/>
    public Task PartitionFailed(
        Key partition,
        EventSequenceNumber sequenceNumber,
        IEnumerable<string> exceptionMessages,
        string exceptionStackTrace,
        FailureKind kind,
        FailedPartitionId? episodeId,
        Guid? deferralId,
        PartitionFailureContext context) =>
        RecordPartitionFailure(partition, sequenceNumber, exceptionMessages, exceptionStackTrace, kind, episodeId, deferralId, context);

    /// <inheritdoc/>
    public Task PartitionFailedWithDeliveryFence(
        Key partition,
        EventSequenceNumber sequenceNumber,
        IEnumerable<string> exceptionMessages,
        string exceptionStackTrace,
        FailureKind kind,
        PartitionFailureContext context) =>
        RecordPartitionFailure(partition, sequenceNumber, exceptionMessages, exceptionStackTrace, kind, null, null, context);

    /// <inheritdoc/>
    public Task FailedPartitionRecovered(Key partition, EventSequenceNumber lastHandledEventSequenceNumber) =>
        FailedPartitionRecovered(partition, lastHandledEventSequenceNumber, EventSequenceNumber.Unavailable);

    /// <inheritdoc/>
    /// <remarks>
    /// Live delivery skips a failed partition, so an event appended after the recovery read the partition but before
    /// the failure is cleared reaches the observer only through catch-up. The check for it therefore runs here, after
    /// the failure is cleared, from the furthest event the recovery read - including events the observer's filters
    /// exclude, which are never counted as handled.
    /// </remarks>
    public async Task FailedPartitionRecovered(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, FailedPartitionId? episodeId = null, Guid? deferralId = null, EventSequenceNumber? retryStart = null, Guid? recoveryToken = null)
    {
        if (IsRetired || _removed) return;
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        var subscription = _subscription;
        var run = _partitionProgressRun;
        if (!await ResolveFailedPartition(partition, new RetryCompletion(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber, episodeId, deferralId, retryStart, recoveryToken))) return;

        var reach = FurthestOf(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);

        // A hold that was there before this read may skip this partition's events, so only one taken during the read owns the follow-up.
        var heldBeforeReading = IsHeldByCatchUp(partition);
        if (IsPartitionProgressRun(subscription, run) && await AdvanceThroughPartitionResults(partition, lastHandledEventSequenceNumber)) await WriteStateAsync();
        if (IsRetired || _removed || PartitionHasPendingWork(partition, heldBeforeReading)) return;

        Skips.Completing(partition, reach);
        logger.FailingPartitionRecovered(partition);
        if (!reach.IsActualValue && retryStart is { IsActualValue: true } start)
        {
            await StartCatchupJobFromRetryStart(partition, start);
        }
        else
        {
            await StartCatchupJobIfNeeded(partition, reach);
        }

        EvaluateSuspectedSkips();
    }

    /// <inheritdoc/>
    public async Task FailedPartitionNotRecovered(Key partition, FailedPartitionId? episodeId = null, Guid? deferralId = null)
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            if (!CanScheduleFailedPartitionRetries() || !IsCurrentRecovery(partition, episodeId, deferralId) ||
                !Failures.TryGet(partition, out var failure) || !CanBeRetried(failure))
            {
                return;
            }

            ForgetRecoveryStart(partition);
            using var scope = logger.BeginObserverScope(_observerId, _observerKey);
            logger.FailingPartitionNotRecovered(partition);
            await RegisterRetryWakeupWithFallback(failure.Id, () => RegisterRetryReminder(failure), ArmFailedPartitionWakeup);
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task FailedPartitionPartiallyRecovered(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, FailedPartitionId? episodeId = null, Guid? deferralId = null)
    {
        if (IsRetired || _removed) return;
        var subscription = _subscription;
        var run = _partitionProgressRun;
        await _alertMutationLock.WaitAsync();
        try
        {
            if (IsRetired || _removed || !IsCurrentRecovery(partition, episodeId, deferralId)) return;
            ForgetRecoveryStart(partition);
            using var scope = logger.BeginObserverScope(_observerId, _observerKey);
            logger.FailingPartitionPartiallyRecovered(partition, lastHandledEventSequenceNumber);
            Skips.Delivered(partition, lastHandledEventSequenceNumber);
            _partitionReadStarts.Remove(partition);
            RecordPartitionResult(partition, lastHandledEventSequenceNumber);
            await WriteStateAsync();
        }
        finally
        {
            _alertMutationLock.Release();
        }

        if (IsPartitionProgressRun(subscription, run) && await AdvanceThroughPartitionResults(partition, lastHandledEventSequenceNumber)) await WriteStateAsync();
    }

    /// <inheritdoc/>
    public async Task<PartitionRecoveryOutcome> TryStartRecoverJobForFailedPartition(Key partition)
    {
        var (outcome, startFailed) = await TryRecoverFailedPartitionForOperator(partition, Failures.TryGet(partition, out var failure) ? failure.Id : null);
        if (startFailed)
        {
            throw new FailedPartitionRecoveryCouldNotStart(partition, _observerKey);
        }
        return outcome;
    }

    /// <inheritdoc/>
    public async Task<ClearPartitionQuarantineResult> ClearPartitionQuarantine(Key partition, bool retry)
    {
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();
        await CancelWebhookProbe();
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        FailedPartition? failure;
        await _alertMutationLock.WaitAsync();
        try
        {
            if (IsRetired || _removed || !Failures.TryGet(partition, out failure))
            {
                logger.SkippingClearPartitionQuarantineBecausePartitionNotFound(partition);
                return new(ClearPartitionQuarantineOutcome.NotFound, PartitionRecoveryOutcome.Started);
            }

            if (!failure.IsQuarantined)
            {
                logger.SkippingClearPartitionQuarantineBecausePartitionNotQuarantined(partition);
                return new(ClearPartitionQuarantineOutcome.NotQuarantined, PartitionRecoveryOutcome.Started);
            }

            if (HasLostItsCatchUp(failure)) throw new PartitionHasToBeReplayed(partition, _observerKey, Definition.Type, Definition.IsReplayable);

            logger.ClearingPartitionQuarantine(partition);
            failures.State.ClearQuarantine(partition);
            ChangeAlertState();
            await WriteFailedPartitions();
            _metrics?.PartitionQuarantineCleared();
        }
        finally
        {
            _alertMutationLock.Release();
        }

        if (!retry)
        {
            await RegisterRetryReminderIfCurrent(failure);
            return new(ClearPartitionQuarantineOutcome.Cleared, PartitionRecoveryOutcome.Started);
        }

        var (retryOutcome, _) = await TryRecoverFailedPartition(partition);
        if (retryOutcome != PartitionRecoveryOutcome.Started)
        {
            await RegisterRetryReminderIfCurrent(failure);
        }

        return new(ClearPartitionQuarantineOutcome.Cleared, retryOutcome);
    }

    /// <inheritdoc/>
    public async Task ClearFailedPartitions()
    {
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (Failures.HasFailedPartitions)
        {
            logger.ClearingFailedPartitions(Failures.Partitions.Count());
            QueueHeldBackDeliveriesOfFailedPartitions();
            await DiscardFailedPartitions(AlertClearedReason.Cleared);
            await RepairMissedDeliveries();
        }

        ScheduleAlertReport();
    }

    static void SetWebhookFailureMetadata(FailedPartition failure, WebhookDeliveryFailurePolicy failurePolicy)
    {
        failure.WebhookDisposition = WebhookProbeOutcome.Disposition(failurePolicy);

        // This deadline belongs to the attempt that just ran, not the next retry.
        failure.Deferral = null;
        failure.RecoveryCursor = new(failure.EffectiveRetryStart, failure.RecoveryCursor?.Mode ?? FailedPartitionRecoveryMode.Live, failure.RecoveryCursor?.ReplayBoundary);
    }

    static TimeSpan GetNextRetryDelay(FailedPartition failure, Observers config)
    {
        var seconds = config.BackoffDelay * Math.Pow(config.ExponentialBackoffDelayFactor, failure.AttemptsInCurrentBudget);
        var maxTime = TimeSpan.FromSeconds(config.MaximumBackoffDelay);

        // Cap before converting: a large attempt count (for example after the retry policy shrank, or with unlimited
        // retries) can make the exponential delay too large for TimeSpan, or infinite.
        if (seconds > config.MaximumBackoffDelay)
        {
            return maxTime;
        }

        var time = TimeSpan.FromSeconds(seconds);

        if (time == TimeSpan.Zero)
        {
            return TimeSpan.FromSeconds(config.BackoffDelay);
        }

        return time;
    }

    /// <summary>
    /// Get the period for the reminder that retries a failed partition.
    /// </summary>
    /// <param name="retryDelay">The delay before the next retry attempt.</param>
    /// <returns>The reminder period.</returns>
    /// <remarks>
    /// The reminder is removed as soon as it is received, so the period only matters if its first tick is never
    /// delivered. That happens when persisting the reminder takes longer than the retry delay - the reminder service
    /// then schedules the next tick one full period after the intended one. Keeping the period at the retry delay
    /// (never below the smallest period the reminder service accepts) bounds how late such a retry can be.
    /// </remarks>
    static TimeSpan GetRetryReminderPeriod(TimeSpan retryDelay) =>
        retryDelay > _minimumRetryReminderPeriod ? retryDelay : _minimumRetryReminderPeriod;

    async Task StartCatchupJobFromRetryStart(Key partition, EventSequenceNumber retryStart)
    {
        // The retry read nothing, so an event stored at or after its start while the partition was failed is only found from there.
        var ownership = Skips.OwnershipTicket(partition);
        try
        {
            await ProbeAndStartCatchupJobFrom(partition, retryStart);
        }
        finally
        {
            Skips.Release(partition, ownership);
        }

        await EvaluateAndRepairMissedDeliveries();
    }

    async Task<(PartitionRecoveryOutcome Outcome, bool StartFailed)> TryRecoverFailedPartition(Key partition, Action? onJobStarted = null, FailedPartitionId? failureId = null)
    {
        await using var admission = await AdmitRehearsalObserverStart();
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();
        await CancelWebhookProbe();
        if (IsRetired) return (PartitionRecoveryOutcome.PartitionNotFound, false);
        if (IsQuarantined)
        {
            logger.SkippingFailedPartitionRecoveryBecauseObserverIsQuarantined();
            return (PartitionRecoveryOutcome.ObserverQuarantined, false);
        }

        if (!Failures.TryGet(partition, out var failure) || !IsExpectedFailure(failure, failureId))
        {
            logger.SkippingFailedPartitionRecoveryBecausePartitionNotFound(partition);
            return (PartitionRecoveryOutcome.PartitionNotFound, false);
        }

        if (failure.IsQuarantined)
        {
            logger.SkippingFailedPartitionRecoveryBecausePartitionIsQuarantined(partition);
            return (PartitionRecoveryOutcome.PartitionQuarantined, false);
        }

        await _alertMutationLock.WaitAsync();
        try
        {
            if (!IsStillFailing(failure)) return (PartitionRecoveryOutcome.PartitionNotFound, false);
            if (failure.Deferral is { } deferral)
            {
                WarnAboutLegacyRetryStart(failure);
                failure.RecoveryCursor = new(RetryStartOf(failure), FailedPartitionRecoveryMode.Live, null);

                // The deferral holds the position until here, and no stored job matches the failure once it is gone.
                StampLegacyRetryStart(failure);
                failure.Deferral = null;
                await WriteFailedPartitions();
                logger.PartitionDeferralOverridden(partition, deferral.Reason, deferral.Until);
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }

        ForgetRecoveryStart(partition);
        var startAttempted = false;
        var jobId = await StartRecoverJobForFailedPartition(failure, () => startAttempted = true);
        if (jobId == Cratis.Choreography.Jobs.JobId.NotSet)
        {
            return (PartitionRecoveryOutcome.Started, ReportJobNotStarted());
        }
        onJobStarted?.Invoke();
        return (PartitionRecoveryOutcome.Started, false);

        bool ReportJobNotStarted()
        {
            if (IsRetired || _removed || !KeyOwnsDefinition)
            {
                logger.FailedPartitionRetryDidNotStart(partition, "ObserverNotActive");
                return false;
            }
            if (startAttempted)
            {
                logger.FailedPartitionRetryDidNotStart(partition, "StartFailed");
                return true;
            }
            logger.FailedPartitionRetryDidNotStart(partition, "RetryScheduled");
            return false;
        }
    }

    async Task<bool> RecordPartitionFailure(
        Key partition,
        EventSequenceNumber sequenceNumber,
        IEnumerable<string> exceptionMessages,
        string exceptionStackTrace,
        FailureKind kind,
        FailedPartitionId? episodeId,
        Guid? deferralId,
        PartitionFailureContext context,
        bool settlesCatchUpSkip = false)
    {
        var stored = await TryRecordPartitionFailure(partition, sequenceNumber, exceptionMessages, exceptionStackTrace, kind, episodeId, deferralId, context, settlesCatchUpSkip);
        if (!stored)
        {
            logger.FailureNotStoredForMovedDefinition(partition, sequenceNumber, _observerId);
        }

        return stored;
    }

    async Task<bool> TryRecordPartitionFailure(
        Key partition,
        EventSequenceNumber sequenceNumber,
        IEnumerable<string> exceptionMessages,
        string exceptionStackTrace,
        FailureKind kind,
        FailedPartitionId? episodeId,
        Guid? deferralId,
        PartitionFailureContext context,
        bool settlesCatchUpSkip)
    {
        // An activation that does not own the definition is not the observer that failed; it records nothing.
        if (IsRetired || _removed)
        {
            return true;
        }

        // False means only that the failure was not stored because the definition moved to another event sequence.
        if (!KeyOwnsDefinition)
        {
            return false;
        }

        var stored = true;
        var quarantineObserver = false;
        TimeSpan? retryDelayToRegister = null;
        Action? undo = null;
        await _alertMutationLock.WaitAsync();
        try
        {
            if (IsRetired || !IsCurrentRecovery(partition, episodeId, deferralId)) return IsRetired || KeyOwnsDefinition;
            if (settlesCatchUpSkip) undo = RememberFailureBeforeSettlement(partition);

            // A 410 reported against an earlier alert lifecycle (e.g. from a job step that outlived a re-registration)
            // must not retire the current registration, but the delivery still failed and is handled as an ordinary failure.
            if (context.WebhookGone is { } reported && reported.LifecycleId != _alertLifecycleId)
            {
                context = context with { WebhookGone = null };
            }

            var config = await GetRetryConfiguration();
            using var scope = logger.BeginObserverScope(_observerId, _observerKey);
            _metrics?.PartitionFailed();
            var partitionWasAlreadyFailed = Failures.TryGet(partition, out var previousFailure);
            var coversRetryStart = false;
            if (previousFailure is not null)
            {
                WarnAboutLegacyRetryStart(previousFailure);
                coversRetryStart = CoversRetryStart(partition, context, previousFailure);
            }
            ForgetPartitionProgress(partition);
            var failure = failures.State.RegisterAttempt(partition, sequenceNumber, exceptionMessages, exceptionStackTrace, kind, coversRetryStart, Definition.Type);

            RememberCatchUpSkipOwner(partition);

            // The current retry has now reached the handler. Its first real failure replaces the client wait.
            if (failure.Deferral?.Reason == PartitionDeferralReason.WaitingForClient) failure.Deferral = null;

            // The epoch is an identity tag: a failure from a non-replay delivery never clears it.
            if (context.ReplayEpoch is { } replayEpoch && (context.RecoveryToken is null || coversRetryStart))
            {
                failure.ReplayEpoch = replayEpoch;
                failure.ReplayUpTo = context.ReplayUpTo;
            }
            if (partitionWasAlreadyFailed)
            {
                logger.PartitionFailedAgain(partition, sequenceNumber, failure.AttemptsInCurrentBudget);
            }
            else
            {
                logger.PartitionFailed(partition, sequenceNumber, FailureKindCode(kind));
            }
            logger.PartitionFailureDetails(partition, exceptionMessages, exceptionStackTrace);

            // Without coalescing, observer state is written before a new failure is stored. It has to keep the partition
            // in flight until then, so a stop in between recovers it on the next activation.
            if (_writeCoalescingInterval <= TimeSpan.Zero && !partitionWasAlreadyFailed && !State.InFlightPartitions.Contains(partition))
            {
                State = State with { InFlightPartitions = new HashSet<Key>(State.InFlightPartitions) { partition } };
                RecordedHandlingState();
            }

            await RecordAbandonedDeliveryFence(failure, kind, context.DeliveryFence);

            // A failed partition's catch-up has stopped, so its claim is released here rather than held until the failure clears.
            // Only the catch-up claim: a replay claim is released by its own job. The hold in CatchingUpPartitions stays.
            ShadowHandOverFailedPartition(partition);
            if (!partitionWasAlreadyFailed)
            {
                State = State with { FailedPartitionCount = State.FailedPartitionCount + 1 };
            }

            _metrics?.LegacyPartitionRetryAttempt();
            var webhook = typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType);
            if (webhook) SetWebhookFailureMetadata(failure, context.Policy);
            if (webhook && context.Policy == WebhookDeliveryFailurePolicy.ParkPartition && context.WebhookGone is { } gone)
            {
                ResetWebhookProbeBudget(failure, gone.LifecycleId);
                var retirementFailureStored = await SaveFailedPartition(partition);
                if (retirementFailureStored && _writeCoalescingInterval <= TimeSpan.Zero) ReleaseInFlightHold(partition);
                await CommitWebhookRetirement(gone.Retirement);
                return retirementFailureStored;
            }

            if (!IsQuarantined)
            {
                quarantineObserver = webhook ? context.Policy == WebhookDeliveryFailurePolicy.PauseObserver : context.Policy != WebhookDeliveryFailurePolicy.ParkPartition && ShouldQuarantineObserver(config);
                if (context.Policy == WebhookDeliveryFailurePolicy.ParkPartition)
                {
                    logger.QuarantiningFailedPartition(partition);
                    failures.State.Quarantine(partition);
                    _metrics?.PartitionQuarantined();
                }
                else if (!quarantineObserver)
                {
                    if ((config.MaxRetryAttempts == 0 || failure.AttemptsInCurrentBudget <= config.MaxRetryAttempts) &&
                        (!webhook || GetRemainingRetryBudget(failure, config) > TimeSpan.Zero))
                    {
                        retryDelayToRegister = webhook ? SetWebhookRetryBackoff(failure, config) : GetNextRetryDelay(failure, config);
                    }
                    else
                    {
                        logger.QuarantiningFailedPartition(partition);
                        failures.State.Quarantine(partition);
                        _metrics?.PartitionQuarantined();
                    }
                }
            }

            if (webhook && !quarantineObserver)
            {
                quarantineObserver = ShouldQuarantineObserver(config);
            }

            // Only a replay can recover a lost catch-up, so failing again schedules no retry.
            if (HasLostItsCatchUp(failure)) retryDelayToRegister = null;

            // Arm durable webhook backoff before persisting it, including coalesced writes.
            if (failure.Deferral is { } backoff && retryDelayToRegister is not null)
            {
                await RegisterRetryWakeupWithFallback(failure.Id, () => RegisterDeferralReminderUnderLock(failure, backoff), ArmFailedPartitionWakeup);
                retryDelayToRegister = null;
            }

            ChangeAlertState();
            if (_writeCoalescingInterval > TimeSpan.Zero)
            {
                // Only this partition is written now, and only once: rewriting every failed partition per failure is
                // what made a burst of failures cost O(n) writes each. The reminder and the observer state, which a
                // burst of failures has in common, are written together by the flush.
                // The durable wakeup goes first so a saved failure never waits for the flush to get a retry; one wakeup serves the whole burst.
                if (retryDelayToRegister is { } fallbackDelay)
                {
                    await RegisterRetryWakeupWithFallback(failure.Id, ArmFailedPartitionWakeup, () => RegisterPartitionRetryWakeup(failure.Id, fallbackDelay));
                }

                stored = await SaveFailedPartition(partition);
                if (retryDelayToRegister is { } pendingDelay)
                {
                    _pendingRetryReminders[failure.Id] = pendingDelay;
                }

                _failureStateWritePending = true;
                EnsureCoalescedWriteTimer();
            }
            else
            {
                if (retryDelayToRegister is { } retryDelay)
                {
                    await RegisterRetryWakeupWithFallback(failure.Id, () => RegisterPartitionRetryWakeup(failure.Id, retryDelay), ArmFailedPartitionWakeup);
                }

                // Fence old reports before the partition write. A crash between the two writes reports whichever
                // partition level actually committed. Reports alone are coalesced, never these source writes.
                await WriteStateAsync();
                stored = await WriteFailedPartitions();

                // A previous attempt may have left the marker behind if its write threw.
                if (stored) ReleaseInFlightHold(partition);
            }

            if (settlesCatchUpSkip) ThrowIfSkippedPartitionRecoveryWasNotStored(partition, stored);
        }
        catch when (undo is not null)
        {
            // An unstored failure must not look like the owner of the skipped events when the conclusion is retried.
            undo();
            throw;
        }
        finally
        {
            _alertMutationLock.Release();
        }

        // Entering quarantine stops jobs, which can call the AlwaysInterleave recovery callbacks. Never hold the
        // source mutation lock over those calls. The separate reporting turn runs after this transition commits.
        if (quarantineObserver)
        {
            if (settlesCatchUpSkip || _catchUpConclusionsInFlight != 0)
            {
                _partitionFailureQuarantinePending = true;

                // A round can also be abandoned with no conclusion in flight, while the observer leaves a state. A
                // transition is refused then, so quarantine enters in its own turn.
                if (_catchUpConclusionsInFlight == 0) this.ScheduleInSeparateTurn(ApplyPendingPartitionFailureQuarantine);
            }
            else
            {
                await EnterPartitionFailureQuarantine();
            }
        }

        return stored;
    }

    Task ApplyPendingPartitionFailureQuarantine()
    {
        if (!_partitionFailureQuarantinePending || _catchUpConclusionsInFlight != 0) return Task.CompletedTask;
        _partitionFailureQuarantinePending = false;
        return IsObserverLive() && KeyOwnsDefinition && !IsQuarantined ? EnterPartitionFailureQuarantine() : Task.CompletedTask;
    }

    Task EnterPartitionFailureQuarantine()
    {
        ArmWebhookProbeAfterFailure();
        return TransitionTo<QuarantinedObserver>();
    }

    Task<Observers> GetRetryConfiguration() =>
        typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType)
            ? Task.FromResult(optionsMonitor.CurrentValue.Webhooks.Retry)
            : configurationProvider.GetFor(_observerKey);

    TimeSpan GetRemainingRetryBudget(FailedPartition failure, Observers config) =>
        config.RetryBudget <= TimeSpan.Zero
            ? TimeSpan.MaxValue
            : config.RetryBudget - (DateTimeOffset.UtcNow - failure.Attempts.Skip(failure.AttemptsBeforeBudgetReset).First().Occurred);

    async Task<bool> ParkExpiredWebhookRetry(FailedPartition failure, Observers config)
    {
        if (!typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType) ||
            failure.AttemptsInCurrentBudget == 0 || GetRemainingRetryBudget(failure, config) > TimeSpan.Zero)
        {
            return false;
        }

        bool quarantineObserver;
        var identity = RetryWakeupIdentity.For(failure);
        await _alertMutationLock.WaitAsync();
        try
        {
            // The inspected retry was expired, but it no longer owns this partition. Do not park its successor.
            if (!TryGetRetryableFailure(failure.Partition, identity, out var current)) return true;
            failure = current;
            failures.State.Quarantine(failure.Partition);
            failure.Deferral = null;
            _metrics?.PartitionQuarantined();
            quarantineObserver = ShouldQuarantineObserver(config);
            ChangeAlertState();
            await WriteStateAsync();
            await WriteFailedPartitions();
            logger.WebhookRetryBudgetExhausted(failure.Partition, config.RetryBudget);
            await RemoveReminder(failure);
        }
        finally
        {
            _alertMutationLock.Release();
        }
        if (quarantineObserver)
        {
            _armWebhookProbe = failure.WebhookDisposition == WebhookFailureDisposition.Retryable;
            await TransitionTo<QuarantinedObserver>();
        }

        return true;
    }

    TimeSpan SetWebhookRetryBackoff(FailedPartition failure, Observers config)
    {
        var now = DateTimeOffset.UtcNow;
        var maximum = TimeSpan.FromSeconds(Math.Max(1, config.MaximumBackoffDelay));
        var schedule = config.BackoffScheduleSeconds.Count > 0 ? config.BackoffScheduleSeconds : Configuration.Webhooks.DefaultBackoffScheduleSeconds;
        double basis = schedule[Math.Clamp(failure.AttemptsInCurrentBudget - 1, 0, schedule.Count - 1)];
        basis = Math.Min(basis, maximum.TotalSeconds);
        var jitter = 0.8 + (Random.Shared.NextDouble() * 0.4);
        var delay = TimeSpan.FromSeconds(Math.Clamp(basis * jitter, 0.001, maximum.TotalSeconds));
        var remaining = GetRemainingRetryBudget(failure, config);
        if (delay > remaining)
        {
            delay = remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(1);
        }
        failure.Deferral = new(Guid.NewGuid(), PartitionDeferralReason.RetryBackoff, now, now + delay, failure.EffectiveRetryStart);
        logger.WebhookRetryScheduled(failure.Partition, failure.AttemptsInCurrentBudget, failure.Deferral.Until);
        return delay;
    }

    /// <summary>
    /// Writes a single failed partition to storage, leaving the others as they are.
    /// </summary>
    /// <param name="partition">The partition to write.</param>
    /// <returns>False if the write was refused because this activation does not own the definition, otherwise true.</returns>
    async Task<bool> SaveFailedPartition(Key partition)
    {
        if (!KeyOwnsDefinition)
        {
            return false;
        }

        if (!Failures.TryGet(partition, out var failure))
        {
            return true;
        }

        // This bypasses the failed partitions storage provider, so it checks ownership against storage the way the
        // provider does.
        try
        {
            await storage.ThrowIfKeyDoesNotOwnStoredDefinition(_observerKey);
        }
        catch (ObserverKeyDoesNotMatchDefinition)
        {
            await RelinquishOwnershipIfMoved();
            return false;
        }

        failure.ObserverId = _observerId;
        var onlyThisPartition = new FailedPartitions { Partitions = [failure] };
        await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).FailedPartitions.Save(_observerId, onlyThisPartition);
        Failures.MarkPersisted(onlyThisPartition);
        PublishFailedPartitionsGauge();
        return true;
    }

    async Task RegisterRetryReminder(FailedPartition failure)
    {
        if (!_observerExists || !KeyOwnsDefinition) return;

        if (failure.Deferral is { } deferral)
        {
            await RegisterDeferralReminderUnderLock(failure, deferral);
            return;
        }

        var config = await GetRetryConfiguration();
        var retryDelay = GetNextRetryDelay(failure, config);
        await RegisterPartitionRetryWakeup(failure.Id, retryDelay);
    }

    /// <summary>
    /// Forgets every failed partition, in memory and in storage, along with the reminders retrying them.
    /// </summary>
    /// <param name="reason">The ending reason to retain for each discarded episode.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The updated observer state and failed partitions are both persisted before returning.
    /// </remarks>
    async Task DiscardFailedPartitions(AlertClearedReason reason)
    {
        await CancelWebhookProbe();
        await _alertMutationLock.WaitAsync();
        try
        {
            foreach (var partition in Failures.Partitions.ToArray())
            {
                _alertEndings[partition.Id] = reason;
                await RemoveReminder(partition);
                failures.State.Remove(partition.Partition);
                ForgetRecoveryStart(partition.Partition);
                _warnedAboutLegacyRetryStarts.Remove(partition.Id);
                ForgetHeldRecovery(partition.Id);
                ReleaseInFlightHold(partition.Partition);
            }

            State = State with { FailedPartitionCount = 0 };
            ChangeAlertState();
            await WriteStateAsync();
            await WriteFailedPartitions();
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    async Task<bool> ResolveFailedPartition(
        Key partition,
        RetryCompletion? retryCompletion = null,
        (FailedPartition Failure, FailedPartitionAttempt LastAttempt)? replayedFailure = null,
        Action? whenCleared = null)
    {
        var episodeId = retryCompletion?.EpisodeId;
        var deferralId = retryCompletion?.DeferralId;
        await _alertMutationLock.WaitAsync();
        try
        {
            if (IsRetired || _removed || !IsCurrentRecovery(partition, episodeId, deferralId)) return false;
            if (retryCompletion is { } completion && IsOutdated(partition, completion))
            {
                logger.OutdatedRetryDidNotRecoverPartition(partition);
                if (CanScheduleFailedPartitionRetries() && Failures.TryGet(partition, out var outdated) && CanBeRetried(outdated))
                {
                    ForgetOutdatedRecoveryStart(outdated);
                    await EnsureFailedPartitionRetryWakeup(outdated);
                }
                return false;
            }

            if (replayedFailure is { } expected &&
                (!Failures.TryGet(partition, out var current) || !ReferenceEquals(current, expected.Failure) || !ReferenceEquals(current.LastAttempt, expected.LastAttempt)))
            {
                return false;
            }

            // Only a replay handles what a lost catch-up missed; a retry has no position to have read it from.
            if (retryCompletion is not null && Failures.TryGet(partition, out var failure) && HasLostItsCatchUp(failure)) return false;
            if (retryCompletion is null || !State.ReplayingPartitions.Contains(partition))
            {
                await PersistResolvedPartition(partition, retryCompletion, whenCleared);
                return true;
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }

        logger.RecoveryDeferredToPartitionReplay(partition);
        await FailedPartitionNotRecovered(partition, episodeId, deferralId);
        return false;
    }

    async Task PersistResolvedPartition(Key partition, RetryCompletion? completion, Action? whenCleared = null)
    {
        if (completion is { } retry)
        {
            var start = TakePartitionReadStart(partition, _ => _.Retry is { } request &&
                request.FromSequenceNumber == retry.RetryStart && request.EpisodeId == retry.EpisodeId &&
                request.DeferralId == retry.DeferralId && request.RecoveryToken == retry.RecoveryToken);
            RecordPartitionResult(partition, retry.LastHandled, retry.LastScanned.IsActualValue ? start : null);

            // The exclusion read interleaves with the writes below. Record the reach before clearing the failure.
            RecordCatchUpSkipReach(partition, FurthestOf(retry.LastHandled, retry.LastScanned));
        }

        if (Failures.TryGet(partition, out var failure))
        {
            _alertEndings[failure.Id] = AlertClearedReason.Recovered;
            _warnedAboutLegacyRetryStarts.Remove(failure.Id);
            failures.State.Remove(partition);
            ForgetRecoveryStart(partition);
            ForgetHeldRecovery(failure.Id);
            State = State with { FailedPartitionCount = State.FailedPartitionCount - 1 };
        }

        ReleaseInFlightHold(partition);
        whenCleared?.Invoke();
        ChangeAlertState();
        await WriteStateAsync();
        await WriteFailedPartitions();
    }

    async Task<Cratis.Choreography.Jobs.JobId> StartRecoverJobForFailedPartition(FailedPartition failedPartition, Action? onStartAttempted = null, RetryReminderTick? tick = null)
    {
        if (IsRetired || _removed) return Cratis.Choreography.Jobs.JobId.NotSet;
        if (IsQuarantined)
        {
            logger.SkippingFailedPartitionRecoveryBecauseObserverIsQuarantined();
            return Cratis.Choreography.Jobs.JobId.NotSet;
        }

        if (IsWithoutClient)
        {
            DeferringRecoveryWithoutClient(logger, failedPartition.Partition);
            return Cratis.Choreography.Jobs.JobId.NotSet;
        }

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (failedPartition.IsQuarantined ||
            HasLostItsCatchUp(failedPartition) ||
            await ParkExpiredWebhookRetry(failedPartition, await GetRetryConfiguration()) ||
            !await IsDeferralDue(failedPartition))
        {
            return Cratis.Choreography.Jobs.JobId.NotSet;
        }

        var usesDeferrals = typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType);
        if (usesDeferrals && await RecoveryInFlight(failedPartition))
        {
            logger.FailedPartitionRetryDidNotStart(failedPartition.Partition, "RecoveryInFlight");
            return JobId.NotSet;
        }

        if (IsHeldByCatchUp(failedPartition.Partition))
        {
            logger.FailedPartitionRetryDidNotStart(failedPartition.Partition, "CatchUpInFlight");
            HoldRecoveryUntilCaughtUp(failedPartition);
            return JobId.NotSet;
        }

        logger.TryingToRecoverFailedPartition(failedPartition.Partition);
        WarnAboutLegacyRetryStart(failedPartition);
        var request = CreateRetryFailedPartitionRequest(failedPartition, usesDeferrals);
        if (usesDeferrals)
        {
            return await StartTrackedRecoveryJob(failedPartition, request, onStartAttempted, tick);
        }

        return (await StartRecoveryJob(failedPartition, request, onStartAttempted, tick)).Job;
    }

    RetryFailedPartitionRequest CreateRetryFailedPartitionRequest(FailedPartition failedPartition, bool usesDeferrals) =>
        new(_observerKey, Definition.Type, failedPartition.Partition, RetryStartOf(failedPartition), Definition.EventTypes)
        {
            ReaderScope = ReaderScope,
            EpisodeId = usesDeferrals || failedPartition.Deferral?.Reason == PartitionDeferralReason.WaitingForClient ? failedPartition.Id : null,
            DeferralId = failedPartition.Deferral?.Id,
            ReplayEpoch = failedPartition.ReplayEpoch,
            ReplayUpTo = failedPartition.ReplayUpTo,
            RecoveryToken = failedPartition.RetryStart?.Token
        };

    bool IsStillFailing(FailedPartition failedPartition) => Failures.Partitions.Any(_ => _.Id == failedPartition.Id);

    bool CanStillStartRecovery(FailedPartition failedPartition) =>
        !IsHeldByCatchUp(failedPartition.Partition) && !IsPartitionReplaying(failedPartition.Partition) && IsStillFailing(failedPartition);

    bool IsPartitionReplaying(Key partition) => State.ReplayingPartitions.Contains(partition);

    async Task<(JobId Job, bool CoversFailure)> StartRecoveryJob(
        FailedPartition failedPartition, RetryFailedPartitionRequest request, Action? onStartAttempted, RetryReminderTick? tick)
    {
        var identity = RetryWakeupIdentity.For(failedPartition);
        var acquiredRequest = request;
        var excludedObsoleteJob = false;
        var stampRefused = false;
        var jobId = await _jobsManager.StartOrResumeObserverJobReportingDrops<IRetryFailedPartition, RetryFailedPartitionRequest>(
            logger,
            () => request,
            requestPredicate: r => r.Key == request.Key && r.EpisodeId == request.EpisodeId && r.DeferralId == request.DeferralId,
            onAlreadyRunningJob: null,
            onResume: RecordStartAttempt,
            onStartNew: RecordStartAttempt,
            onResumeRefused: null,
            concludedJobs: null,
            maxJobsToDrop: RetryJobDropsAvailable,
            onJobsDropped: ConsumeRetryJobDrops,
            stampBeforeStart: StoreLegacyRetryStart,
            isObsolete: IsObsolete,
            restoreRunningJob: job =>
            {
                acquiredRequest = (RetryFailedPartitionRequest)job.Request;
                return Task.CompletedTask;
            },
            canStart: CanStartCurrentRequest);

        if (excludedObsoleteJob)
        {
            _retryJobSweepRequested = true;
            if (_retryJobDropBudget is null) SchedulePartitionRecoveryTurn();
        }

        if (jobId != JobId.NotSet)
        {
            _recoveriesHeldByCatchUp.Remove(failedPartition.Id);
            _operatorRecoveriesAwaitingReminder.Remove(failedPartition.Id);
        }
        else if (IsHeldByCatchUp(failedPartition.Partition))
        {
            // Catch-up took the partition while the jobs were looked up. A reminder that fired stays registered until a retry covers the failure.
            logger.FailedPartitionRetryDidNotStart(failedPartition.Partition, "CatchUpInFlight");
            HoldRecoveryUntilCaughtUp(failedPartition);
            return (jobId, false);
        }

        var coversFailure = await SettleRetryWakeup(failedPartition.Partition, identity, jobId == JobId.NotSet ? null : acquiredRequest, tick);
        return (jobId, coversFailure);

        bool CanStartCurrentRequest() =>
            !stampRefused && KeyOwnsDefinition && CanStillStartRecovery(failedPartition) &&
            Failures.TryGet(request.Key, out var current) && AcquiredRetryCoversFailure(current, acquiredRequest);

        bool IsObsolete(IObserverJobRequest candidate)
        {
            var obsolete = candidate is RetryFailedPartitionRequest retry && IsObsoleteRetryStart(retry);
            excludedObsoleteJob |= obsolete;
            return obsolete;
        }

        // The first job then covers what an earlier version stored, so a later failure continues from there.
        async Task<RetryFailedPartitionRequest> StoreLegacyRetryStart(RetryFailedPartitionRequest toStart)
        {
            await _alertMutationLock.WaitAsync();
            try
            {
                if (!CanStartCurrentRequest() || RetryWakeupIdentity.For(failedPartition) != identity) return toStart;
                if (StampLegacyRetryStart(failedPartition) is not { } token)
                {
                    NoteRetryReadStart(toStart);
                    return toStart;
                }

                stampRefused = true;
                try
                {
                    // A refused write stores no token, also when the definition has moved back before anyone looked.
                    if (!await WriteFailedPartitions()) return toStart;
                    stampRefused = false;
                }
                catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
                {
                    logger.RetryWakeupWriteFailed(failedPartition.Id, exception.GetType().Name);
                    return toStart;
                }
                finally
                {
                    if (stampRefused) UndoLegacyRetryStart(failedPartition, token);
                }

                // Do not move the request or the wakeup to the new identity until the stamp is stored.
                var previous = identity;
                identity = RetryWakeupIdentity.For(failedPartition);
                tick?.Follow(previous, identity);
                var stampedRequest = toStart with { RecoveryToken = token };
                acquiredRequest = stampedRequest;
                if (CanStartCurrentRequest()) NoteRetryReadStart(stampedRequest);
                return stampedRequest;
            }
            finally
            {
                _alertMutationLock.Release();
            }
        }

        void NoteRetryReadStart(RetryFailedPartitionRequest started) =>
            RememberPartitionReadStart(started.Key, ReadStart(started.FromSequenceNumber, ObserverReaderScope.ForRequest(started.ReaderScope, started.EventTypes)) with { Retry = started });

        Task RecordStartAttempt()
        {
            onStartAttempted?.Invoke();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Check whether the observer's failures have reached a threshold that takes it out of service.
    /// </summary>
    /// <param name="config">The <see cref="Observers"/> configuration holding the thresholds.</param>
    /// <returns>True when the observer should be quarantined, false if not.</returns>
    /// <remarks>
    /// For non-webhook observers, a partition whose last attempt timed out does not count toward either threshold. Quarantining stops retries
    /// and needs an operator to undo, which is the right answer for an observer that is wrong and the wrong answer
    /// for one that is only waiting on a congested kernel - the congestion is transient and takes the retries with it
    /// when it clears. Counting timeouts would let a busy period take healthy projections out of service, and the
    /// operator who then cleared the quarantine would find nothing wrong with them.
    /// </remarks>
    bool ShouldQuarantineObserver(Observers config)
    {
        var webhook = typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType);
        var failedPartitionCount = Failures.Partitions.Count(_ => webhook ? _.IsQuarantined : _.Attempts.Any() && _.LastAttempt.Kind != FailureKind.Timeout);
        if (config.QuarantineOnFailedPartitionCount > 0 && failedPartitionCount >= config.QuarantineOnFailedPartitionCount)
        {
            logger.ObserverFailedPartitionCountThresholdReached(failedPartitionCount, config.QuarantineOnFailedPartitionCount);
            return true;
        }

        if (config.QuarantineOnFailedPartitionPercentage > 0.0 && failedPartitionCount > 0)
        {
            var totalObservedPartitions = Failures.Partitions
                .Select(_ => _.Partition)
                .Concat(Failures.ResolvedPartitions.Select(_ => _.Partition))
                .Distinct()
                .Count();

            var failedPartitionRatio = totalObservedPartitions == 0
                ? 0.0
                : (double)failedPartitionCount / totalObservedPartitions;
            if (webhook ? failedPartitionRatio >= config.QuarantineOnFailedPartitionPercentage : failedPartitionRatio > config.QuarantineOnFailedPartitionPercentage)
            {
                logger.ObserverFailedPartitionPercentageThresholdExceeded(failedPartitionRatio, config.QuarantineOnFailedPartitionPercentage);
                return true;
            }
        }

        return false;
    }

    void ArmWebhookProbeAfterFailure() =>
        _armWebhookProbe = IsWebhookSubscription && Failures.Partitions.Any(WebhookProbeEligibility.IsEligible);
}
