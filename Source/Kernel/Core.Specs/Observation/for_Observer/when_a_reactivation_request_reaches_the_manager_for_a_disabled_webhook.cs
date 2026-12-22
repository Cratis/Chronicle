// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reactivation_request_reaches_the_manager_for_a_disabled_webhook : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        await TickReactivation(TimeSpan.FromMinutes(1));
        _validationUnavailable = false;
        await _manager.Update(_definition with { IsActive = false });
        _appendedEventsQueues.ClearReceivedCalls();
        await DeliverRetries();
    }

    [Fact] void should_deliver_one_request_to_the_manager() => _deliveredRetries.ShouldEqual(1);
    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
    [Fact] void should_not_establish_live_delivery() => _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
}
