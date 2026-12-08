// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_a_webhook_cannot_revive_after_acknowledgement : given.an_observer_with_a_persisted_cursor
{
    ObserverState _acknowledged;

    async Task Establish()
    {
        await _observer.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, ["Event1"], SiloAddress.Zero);
        _webhookTargetPolicy.EvaluateForDelivery(Arg.Any<string>(), Arg.Any<EventStoreName?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _acknowledged = _stateStorage.State;
                return new WebhookTargetValidation(false, "Target blocked by policy.");
            });
    }

    Task Because() => _observer.ClearObserverQuarantine();

    [Fact] void should_have_rewound_the_cursor_before_validating_revival() => _acknowledged.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)81UL);
    [Fact] void should_have_cleared_the_reason_before_validating_revival() => _acknowledged.QuarantineReason.ShouldEqual(ObserverQuarantineReason.None);
    [Fact] void should_remain_quarantined_without_the_cursor_reason() =>
        (_stateStorage.State.RunningState, _stateStorage.State.QuarantineReason).ShouldEqual((ObserverRunningState.Quarantined, ObserverQuarantineReason.None));
}
