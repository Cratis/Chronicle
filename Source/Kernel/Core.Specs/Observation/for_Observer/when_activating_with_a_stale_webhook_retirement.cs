// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// An older kernel re-registered the observer without knowing the retirement record, left it behind and released the
/// alert reminder while the retained Gone alert was still open.
/// </summary>
public class when_activating_with_a_stale_webhook_retirement : given.an_observer
{
    long _activationWrites;
    WebhookRetirement? _retirementAfterActivation;

    void Establish() => _stateStorage.State = _stateStorage.State with
    {
        AlertDisposition = AlertDisposition.Active,
        WebhookRetirement = new("https://receiver.example", DateTimeOffset.UtcNow)
    };

    async Task Because()
    {
        await Crash(resetStorageStatistics: false);
        _activationWrites = _storageStats.Writes;
        _retirementAfterActivation = _stateStorage.State.WebhookRetirement;
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    [Fact] void should_write_during_activation() => _activationWrites.ShouldBeGreaterThan(0L);
    [Fact] void should_commit_the_cleared_record_during_activation() => _retirementAfterActivation.ShouldBeNull();
    [Fact] void should_stay_active() => _stateStorage.State.AlertDisposition.ShouldEqual(AlertDisposition.Active);
    [Fact] void should_register_the_alert_reminder() => _silo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.AlertReminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.AtLeastOnce);
    [Fact] Task should_report_the_gone_alert_closed() => _observerAlerts.Received().Reconcile(Arg.Is<ObserverAlertSnapshot>(snapshot => snapshot.WebhookRetirement == null));
}
