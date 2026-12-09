// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_a_legacy_quarantine_has_an_open_incident : for_Observer.given.an_observer_with_durable_alert_history
{
    readonly IncidentId _existing = IncidentId.New();
    bool _reconciled;

    async Task Establish()
    {
        _history.Add(new AlertRaised(
            _existing,
            AlertConditionKind.ObserverQuarantined,
            AlertSeverity.Critical,
            AlertTarget.For(_observerKey, AlertPartition.None),
            new(0, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, FailureKind.Handling, string.Empty)));
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 101UL, RunningState = ObserverRunningState.Quarantined };
        _eventSequence.GetTailSequenceNumber().Returns(80UL);
        _eventSequenceStorage.GetTailSequenceNumber().Returns(80UL);
        await Crash();
    }

    async Task Because()
    {
        await ReportAlerts();
        _reconciled = await ReportAlerts();
    }

    [Fact] void should_reconcile_without_clearing_or_raising_an_incident() =>
        (_reconciled, _history.Count).ShouldEqual((true, 1));

    [Fact] void should_bind_the_cursor_reason_to_the_existing_incident() =>
        (PersistedObserverState.QuarantineEpisodeId, PersistedObserverState.QuarantineReason, PersistedObserverState.QuarantineReasonEpisodeId)
        .ShouldEqual(((Guid?)_existing.Value, ObserverQuarantineReason.CursorAheadOfTail, (Guid?)_existing.Value));
}
