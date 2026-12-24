// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// Identifies the durable wakeup that repairs missing failed-partition retry reminders.
    /// </summary>
    internal const string FailedPartitionWakeupReminderName = "chronicle-observer:failed-partitions";

    readonly Dictionary<FailedPartitionId, RetryReminderTick> _retryReminderTicks = [];
    IGrainReminder? _failedPartitionWakeup;

    /// <summary>
    /// A lost catch-up has no position to retry from and needs a replay, so it never gets a retry wakeup, even when it is not quarantined.
    /// </summary>
    /// <param name="failure">The failure to check.</param>
    /// <returns>True when an automatic retry can recover it.</returns>
    static bool CanBeRetried(FailedPartition failure) => !failure.IsQuarantined && !HasLostItsCatchUp(failure);

    bool HasReminderOwner() => _observerExists && KeyOwnsDefinition;

    bool CanScheduleFailedPartitionRetries() =>
        !_retirementClearingFailed && HasReminderOwner() && !IsRetired && !_removed && !IsQuarantined;

    bool TryGetRetryableFailure(Key partition, RetryWakeupIdentity identity, [NotNullWhen(true)] out FailedPartition? failure) =>
        Failures.TryGet(partition, out failure) && CanBeRetried(failure) && RetryWakeupIdentity.For(failure) == identity;

    /// <summary>
    /// All partition reminder registrations and tick cleanup share the source mutation lock. A registration
    /// invalidates the tick even if its storage call throws: the provider may already have written the new row.
    /// </summary>
    /// <param name="episode">The failed-partition episode.</param>
    /// <param name="delay">The delay before the reminder fires.</param>
    /// <returns>The registered reminder.</returns>
    Task<IGrainReminder> RegisterPartitionRetryWakeup(FailedPartitionId episode, TimeSpan delay)
    {
        if (_retryReminderTicks.TryGetValue(episode, out var tick)) tick.Superseded = true;
        return this.RegisterOrUpdateReminder(PartitionReminderName(episode), delay, GetRetryReminderPeriod(delay));
    }

    async Task RegisterRetryReminderIfCurrent(FailedPartition failure)
    {
        var identity = RetryWakeupIdentity.For(failure);
        await _alertMutationLock.WaitAsync();
        try
        {
            if (CanScheduleFailedPartitionRetries() && TryGetRetryableFailure(failure.Partition, identity, out var current))
            {
                await RegisterRetryReminder(current);
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    async Task ReceivePartitionRetryReminder(string name)
    {
        FailedPartition? failure;
        RetryReminderTick tick;
        await _alertMutationLock.WaitAsync();
        try
        {
            if (_retirementClearingFailed || await QueueRecoveryRequestedByOperator(name)) return;

            // Main also registered raw partition keys. A canonical match takes priority over a legacy key.
            failure = RetryableFailureForReminder(name);
            if (failure is null)
            {
                await UnregisterReminderNamed(name);
                return;
            }
            if (!_subscription.IsSubscribed || _retryReminderTicks.ContainsKey(failure.Id)) return;

            tick = new(RetryWakeupIdentity.For(failure), await this.GetReminder(name));
            _retryReminderTicks.Add(failure.Id, tick);
        }
        finally
        {
            _alertMutationLock.Release();
        }

        try
        {
            await StartRecoverJobForFailedPartition(failure, tick: tick);
        }
        finally
        {
            await _alertMutationLock.WaitAsync();
            try
            {
                _retryReminderTicks.Remove(tick.Identity.Episode);
            }
            finally
            {
                _alertMutationLock.Release();
            }
        }
    }

    /// <summary>
    /// Queues the retry an operator asked for when an earlier start got no job. That start put the partition back in
    /// quarantine, which the operator's request overrides. Called with the mutation lock held.
    /// </summary>
    /// <param name="name">The name of the reminder that fired.</param>
    /// <returns>True when a recovery was queued.</returns>
    async Task<bool> QueueRecoveryRequestedByOperator(string name)
    {
        var failure = Failures.Partitions.FirstOrDefault(_ => IsNamedByRetryReminder(_, name) && _operatorRecoveriesAwaitingReminder.Contains(_.Id));
        if (failure is null) return false;

        _operatorRecoveriesAwaitingReminder.Remove(failure.Id);
        if (CannotRecoverFromReminder()) return false;

        // The request is only remembered in memory, so a partition that is not quarantined keeps its reminder.
        if (!CanBeRetried(failure)) await UnregisterReminderNamed(name);
        QueueReleasedRecovery(failure.Id, requestedByOperator: true);
        SchedulePartitionRecoveryTurn();
        return true;
    }

    FailedPartition? RetryableFailureForReminder(string name)
    {
        if (!CanScheduleFailedPartitionRetries()) return null;
        var failure = Failures.Partitions.FirstOrDefault(_ => PartitionReminderName(_.Id) == name) ??
            Failures.Partitions.FirstOrDefault(_ => _.Partition.ToString() == name);
        return failure is not null && CanBeRetried(failure) ? failure : null;
    }

    async Task<bool> SettleRetryWakeup(Key partition, RetryWakeupIdentity identity, RetryFailedPartitionRequest? acquired, RetryReminderTick? tick)
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            if (!CanSettleRetryWakeup(tick) || !TryGetRetryableFailure(partition, identity, out var current)) return false;
            return await SettleRetryWakeupUnderLock(current, identity, acquired, tick);
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    bool CanSettleRetryWakeup(RetryReminderTick? tick) =>
        CanScheduleFailedPartitionRetries() && (tick is null || (_subscription.IsSubscribed && !IsWithoutClient));

    async Task<bool> SettleRetryWakeupUnderLock(
        FailedPartition failure, RetryWakeupIdentity identity, RetryFailedPartitionRequest? acquired, RetryReminderTick? tick)
    {
        var ownsTick = tick?.Owns(identity) == true;
        if (AcquiredRetryCoversFailure(failure, acquired))
        {
            await CompleteRetryWakeupHandoff(failure, ownsTick ? tick!.Row : null);
            return true;
        }

        if (tick is null || ownsTick) await RetainRetryWakeup(failure, tick?.Row);
        return false;
    }

    bool AcquiredRetryCoversFailure(FailedPartition failure, RetryFailedPartitionRequest? acquired) =>
        acquired is not null && IsCurrentRecovery(failure.Partition, acquired.EpisodeId, acquired.DeferralId) &&
        CoversRetryStart(failure, acquired.FromSequenceNumber, acquired.RecoveryToken);

    async Task CompleteRetryWakeupHandoff(FailedPartition failure, IGrainReminder? firedRow)
    {
        _retriesWithoutJob.Remove(failure.Id);
        if (failure.Deferral is null && firedRow is not null)
        {
            // Use the handle observed before acquisition, not a lookup by name. Re-registration cannot run
            // while deletion is in flight, even on stores that delete by name rather than checking the handle.
            await this.UnregisterReminder(firedRow);
        }
    }

    async Task RetainRetryWakeup(FailedPartition failure, IGrainReminder? firedRow)
    {
        try
        {
            await RegisterRetryReminderAfterNoJob(failure);
            if (firedRow is not null && firedRow.ReminderName != PartitionReminderName(failure.Id))
            {
                await this.UnregisterReminder(firedRow);
            }
        }
        catch (Exception ex) when (firedRow is not null && ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.RetryWakeupWriteFailed(failure.Id, ex.GetType().Name);
        }
    }

    /// <summary>
    /// Called with the mutation lock held, before publishing a failure that has no canonical reminder.
    /// </summary>
    /// <returns>A task that completes when the wakeup is armed.</returns>
    async Task ArmFailedPartitionWakeup()
    {
        _failedPartitionWakeup ??= await this.GetReminder(FailedPartitionWakeupReminderName) ??
            await this.RegisterOrUpdateReminder(
                FailedPartitionWakeupReminderName,
                _writeCoalescingInterval + _minimumRetryReminderPeriod,
                _minimumRetryReminderPeriod);
    }

    /// <summary>
    /// Schedules the retry of a failure whose fired reminder may already be gone. One failed write must not leave
    /// it without a durable trigger, so the other wakeup is registered instead. Called with the mutation lock held.
    /// </summary>
    /// <param name="episode">The failed-partition episode.</param>
    /// <param name="register">Registers the preferred wakeup.</param>
    /// <param name="fallback">Registers the other wakeup.</param>
    /// <returns>A task that completes when a durable wakeup is registered.</returns>
    /// <remarks>
    /// The preferred wakeup is always written, even when a row exists: that row may belong to a tick about to delete it.
    /// When both writes fail the first error is rethrown as it is, since the caller tells a timeout from its type.
    /// </remarks>
    async Task RegisterRetryWakeupWithFallback(FailedPartitionId episode, Func<Task> register, Func<Task> fallback)
    {
        try
        {
            await register();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.RetryWakeupWriteFailed(episode, ex.GetType().Name);
            if (!await TryRegisterFallbackWakeup(episode, fallback)) throw;
        }
    }

    async Task<bool> TryRegisterFallbackWakeup(FailedPartitionId episode, Func<Task> fallback)
    {
        try
        {
            await fallback();
            return true;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.RetryWakeupWriteFailed(episode, ex.GetType().Name);
            return false;
        }
    }

    /// <summary>
    /// Outdated completion can't rely on another callback. Confirm one durable trigger before tolerating an error.
    /// </summary>
    /// <param name="failure">The failure that needs a durable wakeup.</param>
    /// <returns>A task that completes when a durable wakeup is confirmed.</returns>
    /// <exception cref="AggregateException">Neither the shared wakeup nor the canonical reminder could be registered.</exception>
    async Task EnsureFailedPartitionRetryWakeup(FailedPartition failure)
    {
        try
        {
            if (await this.GetReminder(PartitionReminderName(failure.Id)) is not null) return;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.RetryWakeupWriteFailed(failure.Id, ex.GetType().Name);
        }

        Exception? sharedWakeupError = null;
        try
        {
            await ArmFailedPartitionWakeup();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            sharedWakeupError = ex;
            logger.RetryWakeupWriteFailed(failure.Id, ex.GetType().Name);
        }

        try
        {
            await RegisterRetryReminder(failure);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.RetryWakeupWriteFailed(failure.Id, ex.GetType().Name);
            if (sharedWakeupError is not null) throw new AggregateException(sharedWakeupError, ex);
        }
    }

    /// <summary>
    /// Both the flush and the shared tick reconcile under the same lock as every arm. A flush must not drop
    /// a guard for a failure outside its batch; a failed lookup is not proof that the guard can be deleted.
    /// </summary>
    /// <param name="restoreMissing">Whether to restore missing canonical reminders.</param>
    /// <param name="registered">The episodes whose canonical reminders were already registered by the flush.</param>
    /// <returns>A task that completes when reconciliation finishes.</returns>
    async Task ReleaseFailedPartitionWakeup(bool restoreMissing = false, IReadOnlySet<FailedPartitionId>? registered = null)
    {
        if (_retirementClearingFailed) return;
        var wakeup = _failedPartitionWakeup ?? await this.GetReminder(FailedPartitionWakeupReminderName);
        if (wakeup is null) return;

        if (CanScheduleFailedPartitionRetries() && !await ConfirmCanonicalRetryWakeups(restoreMissing, registered)) return;

        // An unregister that throws may still delete the row. Do not reuse its cached handle.
        _failedPartitionWakeup = null;
        await this.UnregisterReminder(wakeup);
    }

    async Task<bool> ConfirmCanonicalRetryWakeups(bool restoreMissing, IReadOnlySet<FailedPartitionId>? registered)
    {
        var covered = true;
        var restored = 0;
        foreach (var failure in Failures.Partitions.Where(_ => CanBeRetried(_) && registered?.Contains(_.Id) != true))
        {
            try
            {
                if (await this.GetReminder(PartitionReminderName(failure.Id)) is not null) continue;
                if (!restoreMissing) return false;
                await RegisterRetryReminder(failure);
                restored++;
            }
            catch (Exception ex) when (restoreMissing && ObservationOnlyFailures.CanBeContained(ex))
            {
                covered = false;
                logger.RetryWakeupWriteFailed(failure.Id, ex.GetType().Name);
            }
        }

        if (restored > 0) logger.FailedPartitionRetryWakeupsRestored(restored);
        return covered;
    }

    async Task ReceiveFailedPartitionWakeup()
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            await ReleaseFailedPartitionWakeup(restoreMissing: true);
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    readonly record struct RetryWakeupIdentity(FailedPartitionId Episode, (EventSequenceNumber Position, Guid? Token) Start, PartitionDeferral? Deferral)
    {
        public static RetryWakeupIdentity For(FailedPartition failure) =>
            new(failure.Id, (failure.EffectiveRetryStart, failure.RetryStart?.Token), failure.Deferral);
    }

    sealed class RetryReminderTick(RetryWakeupIdentity identity, IGrainReminder? row)
    {
        public RetryWakeupIdentity Identity { get; private set; } = identity;
        public IGrainReminder? Row { get; } = row;
        public bool Superseded { get; set; }

        public bool Owns(RetryWakeupIdentity identity) => !Superseded && Identity == identity;

        public void Follow(RetryWakeupIdentity previous, RetryWakeupIdentity current)
        {
            if (Identity == previous) Identity = current;
        }
    }
}
