// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_webhook_is_updated_before_its_reactivation_request_arrives : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        await TickReactivation(TimeSpan.FromMinutes(1));
        _validationUnavailable = false;

        var updated = _definition with { EventTypes = ["Event1"] };
        _eventStoreStorage.Webhooks.Get(Arg.Any<WebhookId>()).Returns(updated);
        await _manager.Update(updated);
        await DeliverRetries();
    }

    [Fact] void should_clear_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldBeNull();
    [Fact] async Task should_subscribe_with_the_updated_definition() => (await _observer.GetSubscription()).EventTypes.Count.ShouldEqual(1);
}
