// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// Identifies the durable wakeup that guarantees persisted failed partitions get a retry reminder under write coalescing.
    /// </summary>
    internal const string FailedPartitionWakeupReminderName = "chronicle-observer:failed-partitions";

    IGrainReminder? _failedPartitionWakeup;

    /// <summary>
    /// Registers the wakeup once per burst of failures, before the first failed partition is saved.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task ArmFailedPartitionWakeup()
    {
        if (_failedPartitionWakeup is not null) return;

        _failedPartitionWakeup = await this.RegisterOrUpdateReminder(
            FailedPartitionWakeupReminderName,
            _writeCoalescingInterval + _minimumRetryReminderPeriod,
            _minimumRetryReminderPeriod);
    }

    /// <summary>
    /// Unregisters the wakeup armed by this activation, once the retry reminders are durable.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task ReleaseFailedPartitionWakeup()
    {
        if (_failedPartitionWakeup is null) return;

        await this.UnregisterReminder(_failedPartitionWakeup);
        _failedPartitionWakeup = null;
    }

    /// <summary>
    /// Re-arms the retry reminder of every persisted failed partition that has none, then releases the wakeup.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task ReceiveFailedPartitionWakeup()
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            var restored = 0;
            if (!(IsRetired || _removed || IsQuarantined))
            {
                foreach (var failure in Failures.Partitions.Where(_ => !_.IsQuarantined).ToArray())
                {
                    if (await this.GetReminder(PartitionReminderName(failure.Id)) is null)
                    {
                        await RegisterRetryReminder(failure);
                        restored++;
                    }
                }
            }

            if (restored > 0)
            {
                logger.FailedPartitionRetryWakeupsRestored(restored);
            }

            await UnregisterReminderNamed(FailedPartitionWakeupReminderName);
            _failedPartitionWakeup = null;
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }
}
