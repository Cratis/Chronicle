// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reactivation_reminder_arrives_for_a_removed_webhook : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();

        _validationUnavailable = false;
        _eventStoreStorage.Webhooks.Has(Arg.Any<WebhookId>()).Returns(false);
        _appendedEventsQueues.ClearReceivedCalls();
        await TickReactivation(TimeSpan.FromMinutes(1));
    }

    [Fact] void should_remove_the_reactivation_reminder() => ShouldRemoveReactivationReminder();
    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
    [Fact] void should_not_establish_live_delivery() => _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
}
