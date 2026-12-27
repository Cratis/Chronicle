// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    public async Task Retire()
    {
        ThrowIfSealed();
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        logger.RetiringObserver();
        if (State.WebhookRetirement is not null) return;

        // Detach delivery before fallible job cleanup. Probing an absent namespace must not create state
        // or alert work, even when the shared projection definition exists elsewhere.
        await Unsubscribe();
        _isPreparingCatchup = false;
        NotePreparationEnded();
        if (!_observerExists) return;

        // Desired inactivity is forward-only: reconciliation or cleanup failure never restores Active.
        await CommitRetired();
        await RequireAlertReconciliation();
        await DiscardFailedPartitions(AlertClearedReason.Removed);
    }

    /// <summary>
    /// Commits Gone retirement under the alert mutation lock, after saving the failed delivery's checkpoint.
    /// </summary>
    /// <param name="retirement">The retained fault.</param>
    /// <returns>Awaitable task.</returns>
    async Task CommitWebhookRetirement(WebhookRetirement retirement)
    {
        if (IsRetired || !_observerExists) return;
        if (!_alertReminderRegistered)
        {
            await this.RegisterOrUpdateReminder(AlertReminderName, AlertReminderDueTime, _minimumRetryReminderPeriod);
            _alertReminderRegistered = true;
        }

        // Retain the routing and replay positions; generic Retire deliberately discards failed partitions.
        SupersedeRecoveryAfterQuarantine();
        _webhookRetirement = retirement;
        _alertDisposition = AlertDisposition.Retired;
        ClearCatchUpSkips();
        ChangeAlertState();
        await WriteStateAsync();
        ScheduleAlertReportTurn();
    }
}
