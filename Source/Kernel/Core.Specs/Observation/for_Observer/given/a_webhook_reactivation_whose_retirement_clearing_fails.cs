// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;
using Orleans.TestKit.Reminders;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// A deferred reactivation whose request is about to reach the manager with a target that validates again, on storage
/// that can fail the write clearing the retirement.
/// </summary>
public class a_webhook_reactivation_whose_retirement_clearing_fails : a_gone_retired_webhook_with_a_manager
{
    protected readonly snapshotting_observer_state_storage _snapshottingStateStorage = new();
    protected IGrainReminder? _reminderAfterSealedTick;
    protected int _requestsAfterSealedTick;

    public a_webhook_reactivation_whose_retirement_clearing_fails() => UseSnapshottingStateStorage(_silo);

    protected override ObserverState PersistedObserverState => _snapshottingStateStorage.PersistedState;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState)
    {
        UseSnapshottingStateStorage(silo);
        silo.AddProbe(_ => _observedManager);
    }

    async Task Establish()
    {
        _validationUnavailable = true;
        await Reregister();
        await TickReactivation(TimeSpan.FromMinutes(1));
        _validationUnavailable = false;
    }

    protected async Task FailClearingAndTickTheSealedActivation(bool afterCommit)
    {
        _snapshottingStateStorage.FailNextClearingOfWebhookRetirement(new IOException("Write failed"), afterCommit);
        await DeliverRetries();
        await TickReactivation(TimeSpan.FromMinutes(2));
        _requestsAfterSealedTick = _retries.Count;
        _reminderAfterSealedTick = await _silo.ReminderRegistry.GetReminder(default, _reminderName);
    }

    /// <summary>
    /// Activates the observer afresh from storage. The reminder table outlives an activation, so whatever is still
    /// registered is carried over to the fresh silo.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task ActivateFromStorage()
    {
        var reminders = await _silo.ReminderRegistry.GetReminders(default);
        await Crash();
        foreach (var reminder in reminders.Cast<TestReminder>())
        {
            await _silo.ReminderRegistry.RegisterOrUpdateReminder(default, reminder.ReminderName, reminder.DueTime, reminder.Period);
        }
    }

    /// <summary>
    /// Ticks the manager's subscription reminder, which only happens when the manager has registered it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task TickSubscription()
    {
        if (await GetSubscriptionReminder() is not { } reminder) return;

        await _manager.ReceiveReminder(reminder.ReminderName, new TickStatus(DateTime.UtcNow, TimeSpan.FromMinutes(1), DateTime.UtcNow));
    }

    protected Task<IGrainReminder?> GetSubscriptionReminder() =>
        _managerSilo.ReminderRegistry.GetReminder(default, $"webhook-subscribe:{_definition.Identifier}");

    void UseSnapshottingStateStorage(TestKitSilo silo) =>
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _snapshottingStateStorage : null!;
}
