// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_webhook_is_disabled_as_its_retirement_is_cleared_by_a_reactivation : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        _validationUnavailable = false;

        // Enabled for as long as the observer reads as retired, so only a read made after the clear sees the change.
        _eventStoreStorage.Webhooks.Get(Arg.Any<WebhookId>())
            .Returns(_ => _stateStorage.State.WebhookRetirement is null ? _definition with { IsActive = false } : _definition);
        _appendedEventsQueues.ClearReceivedCalls();
        await TickReactivation(TimeSpan.FromMinutes(1));
    }

    [Fact] async Task should_not_stay_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_remove_the_reactivation_reminder() => ShouldRemoveReactivationReminder();
    [Fact] void should_not_establish_live_delivery() => _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
}
