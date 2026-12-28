// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reactivation_reminder_arrives_for_a_disabled_webhook : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        _eventStoreStorage.Webhooks.Get(Arg.Any<WebhookId>()).Returns(_definition with { IsActive = false });
        await TickReactivation(TimeSpan.FromMinutes(1));
    }

    [Fact] void should_remove_the_reactivation_reminder() => ShouldRemoveReactivationReminder();
    [Fact] void should_not_ask_the_manager() => _retries.ShouldBeEmpty();
}
