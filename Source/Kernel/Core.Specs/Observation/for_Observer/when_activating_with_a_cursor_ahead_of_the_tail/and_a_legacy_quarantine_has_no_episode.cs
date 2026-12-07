// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Alerts;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_a_legacy_quarantine_has_no_episode : given.an_observer_with_a_persisted_cursor
{
    readonly Guid _existingEpisode = Guid.NewGuid();
    ObserverState _beforeAdoption;

    protected override ObserverRunningState PersistedRunningState => ObserverRunningState.Quarantined;

    void Establish() => _observerAlerts.Reconcile(Arg.Any<ObserverAlertSnapshot>()).Returns(call =>
    {
        var snapshot = call.Arg<ObserverAlertSnapshot>();
        return new ObserverAlertReceipt(snapshot.LifecycleId, snapshot.Revision, ObserverAlertReconciliation.RetryRequired, _existingEpisode);
    });

    async Task Because()
    {
        _beforeAdoption = PersistedObserverState;
        await ReportAlerts();
    }

    [Fact] void should_leave_the_reason_unbound_before_adoption() =>
        (_beforeAdoption.QuarantineReason, _beforeAdoption.QuarantineReasonEpisodeId)
        .ShouldEqual((ObserverQuarantineReason.None, null));

    [Fact] void should_record_the_cursor_reason_against_the_adopted_episode() =>
        (PersistedObserverState.QuarantineReason, PersistedObserverState.QuarantineReasonEpisodeId)
        .ShouldEqual((ObserverQuarantineReason.CursorAheadOfTail, (Guid?)_existingEpisode));
}
