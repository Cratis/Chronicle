// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    public Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId = null, Guid? expectedDeferralId = null) =>
        RecordPartitionDeferral(partition, deferral, episodeId, expectedDeferralId, default, false);

    /// <inheritdoc/>
    public Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, ReplayEpoch? replayEpoch) =>
        RecordPartitionDeferral(partition, deferral, episodeId, expectedDeferralId, new(ReplayEpoch: replayEpoch), false);

    /// <inheritdoc/>
    public Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, ReplayEpoch? replayEpoch, EventSequenceNumber? replayUpTo) =>
        RecordPartitionDeferral(partition, deferral, episodeId, expectedDeferralId, new(ReplayEpoch: replayEpoch, ReplayUpTo: replayUpTo), true);

    /// <inheritdoc/>
    public Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, PartitionFailureContext context) =>
        RecordPartitionDeferral(partition, deferral, episodeId, expectedDeferralId, context, true);

    /// <inheritdoc/>
    public async Task<bool> CanResumeFailedPartition(Key partition, FailedPartitionId? episodeId = null, Guid? deferralId = null)
    {
        if (IsRetired || _removed || IsQuarantined || !_subscription.IsSubscribed) return false;
        if (!Failures.TryGet(partition, out var failure)) return episodeId is null && deferralId is null;

        // Catch-up and replay do not own the failed episode. Even after its deadline, leave delivery to the
        // episode's recovery job: an unfenced completion must not clear or overwrite the durable resume position.
        if (episodeId is null && deferralId is null && failure.Deferral is { } deferral)
        {
            await RegisterDeferralReminder(failure, deferral);
            return false;
        }

        return IsCurrentRecovery(partition, episodeId, deferralId) && !failure.IsQuarantined &&
            !await ParkExpiredWebhookRetry(failure, await GetRetryConfiguration()) && await IsDeferralDue(failure);
    }

    bool IsCurrentRecovery(Key partition, FailedPartitionId? episodeId, Guid? deferralId)
    {
        if (!Failures.TryGet(partition, out var failure)) return episodeId is null && deferralId is null;
        return (episodeId is null || episodeId == failure.Id) && failure.Deferral?.Id == deferralId;
    }

    async Task<bool> IsDeferralDue(FailedPartition failure)
    {
        if (failure.Deferral is not { } deferral) return true;
        if (deferral.Until <= DateTimeOffset.UtcNow) return true;
        await RegisterDeferralReminder(failure, deferral);
        return false;
    }

    Task<IGrainReminder> RegisterDeferralReminderUnderLock(FailedPartition failure, PartitionDeferral deferral)
    {
        var delay = deferral.Until - DateTimeOffset.UtcNow;
        if (delay <= TimeSpan.Zero) delay = TimeSpan.FromMilliseconds(1);
        return RegisterPartitionRetryWakeup(failure.Id, delay);
    }

    async Task RegisterDeferralReminder(FailedPartition failure, PartitionDeferral deferral)
    {
        var identity = RetryWakeupIdentity.For(failure) with { Deferral = deferral };
        await _alertMutationLock.WaitAsync();
        try
        {
            if (CanScheduleFailedPartitionRetries() && TryGetRetryableFailure(failure.Partition, identity, out var current))
            {
                await RegisterDeferralReminderUnderLock(current, deferral);
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    async Task ReconcilePartitionDeferrals()
    {
        // The deferrals of an activation that does not own the definition are the real observer's; a reminder for
        // them would only keep reactivating this inert grain.
        await _alertMutationLock.WaitAsync();
        try
        {
            if (!CanScheduleFailedPartitionRetries()) return;
            foreach (var failure in Failures.Partitions.Where(_ => _.Deferral is not null && !_.IsQuarantined))
            {
                await RegisterDeferralReminderUnderLock(failure, failure.Deferral!);
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    async Task RecordPartitionDeferral(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, PartitionFailureContext context, bool boundSupplied)
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            // A replay that covers the whole observer owns no episode. A deferral stored before it may resume later than the replay
            // got to, so it must not turn the report away; the earliest start is kept below. A replay that was replaced has no say.
            var reportedByReplay = episodeId is null && expectedDeferralId is null && context.ReplayJobId is { } replayJob &&
                !_shadowClaims.IsHeldByOtherWork(ClaimHolderKind.ObserverReplay, null, replayJob, null);
            if (IsRetired || _removed || IsQuarantined || (!reportedByReplay && !IsCurrentRecovery(partition, episodeId, expectedDeferralId))) return;
            var exists = Failures.TryGet(partition, out var failure);
            failure ??= new() { Partition = partition };

            var coversRetryStart = exists && CoversRetryStart(partition, context, failure);
            if (exists)
            {
                WarnAboutLegacyRetryStart(failure);
                var start = RetryStartOf(failure);
                if (start.IsActualValue && (!deferral.ResumeFrom.IsActualValue || (!coversRetryStart && start < deferral.ResumeFrom)))
                {
                    deferral = deferral with { ResumeFrom = start };
                }
            }

            // A crash here leaves at worst a harmless wake-up. Never commit a deadline without its wake-up.
            await RegisterRetryWakeupWithFallback(failure.Id, () => RegisterDeferralReminderUnderLock(failure, deferral), ArmFailedPartitionWakeup);
            if (!exists)
            {
                Failures.Partitions = Failures.Partitions.Append(failure).ToArray();
                State = State with { FailedPartitionCount = State.FailedPartitionCount + 1 };
            }

            _pendingRetryReminders.Remove(failure.Id);
            var deferred = Failures.Defer(partition, deferral);
            deferred.RetryStart = new(deferral.ResumeFrom, Guid.NewGuid());
            if (context.ReplayEpoch is { } replayEpoch && (context.RecoveryToken is null || coversRetryStart))
            {
                // The legacy overload does not carry a bound. Within the same replay it must not erase the bound an earlier
                // report stored; a different replay starts without one. An explicit bound, even null, is always honoured.
                var sameReplay = deferred.ReplayEpoch == replayEpoch;
                deferred.ReplayUpTo = boundSupplied || !sameReplay ? context.ReplayUpTo : deferred.ReplayUpTo;
                deferred.ReplayEpoch = replayEpoch;
            }
            ChangeAlertState();
            await WriteFailedPartitions();
            await WriteStateAsync();
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }
}
