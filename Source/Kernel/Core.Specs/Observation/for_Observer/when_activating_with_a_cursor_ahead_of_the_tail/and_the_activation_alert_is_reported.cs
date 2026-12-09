// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Alerts;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_activation_alert_is_reported : given.an_observer_with_a_persisted_cursor
{
    Task Because() => _silo.TimerRegistry.FireAllAsync();

    [Fact] async Task should_report_quarantine_without_a_failed_partition() =>
        await _observerAlerts.Received().Reconcile(Arg.Is<ObserverAlertSnapshot>(snapshot =>
            snapshot.IsQuarantined && snapshot.FailedPartitions.Count == 0));
}
