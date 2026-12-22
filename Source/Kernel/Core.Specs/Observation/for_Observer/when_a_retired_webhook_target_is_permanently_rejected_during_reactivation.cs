// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retired_webhook_target_is_permanently_rejected_during_reactivation : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();

        _appendedEventsQueues.ClearReceivedCalls();
        _validationPermanentlyRejected = true;
        await TickAndDeliverRetry(TimeSpan.FromMinutes(1));
    }

    [Fact] void should_remove_the_reactivation_reminder() => ShouldRemoveReactivationReminder();
    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
    [Fact] void should_quarantine_the_observer() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Quarantined);
    [Fact] void should_not_establish_live_delivery() => _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
}
