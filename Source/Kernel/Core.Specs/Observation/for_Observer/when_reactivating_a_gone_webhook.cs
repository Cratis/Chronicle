// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_reactivating_a_gone_webhook : given.a_gone_retired_webhook_with_a_manager
{
    bool _raisedBeforeRegistration;

    async Task Because()
    {
        _raisedBeforeRegistration = _openIncidents.Any(incident => incident.Condition == AlertConditionKind.WebhookReceiverGone);
        await Reregister();
        await ReportAlerts();
        await DeliverParkedEvents();
    }

    [Fact] void should_preserve_the_first_undelivered_event_and_replay_boundary()
    {
        var checkpoint = _failedPartitionsState.Partitions.Single();
        checkpoint.EffectiveRecoveryCursor.Position.ShouldEqual((EventSequenceNumber)42UL);
        checkpoint.ReplayEpoch.ShouldEqual(_replay);
        checkpoint.ReplayUpTo.ShouldEqual((EventSequenceNumber)60UL);
        checkpoint.Attempts.Count().ShouldEqual(1);
    }

    [Fact] void should_resume_delivery_at_the_unacknowledged_event_up_to_the_replay_boundary() =>
        _delivered.ShouldEqual([(EventSequenceNumber)42UL, (EventSequenceNumber)60UL]);

    [Fact] void should_clear_the_gone_incident_when_the_unchanged_registration_is_applied()
    {
        _raisedBeforeRegistration.ShouldBeTrue();
        _stateStorage.State.WebhookRetirement.ShouldBeNull();
        _openIncidents.ShouldNotContain(incident => incident.Condition == AlertConditionKind.WebhookReceiverGone);
    }
}
