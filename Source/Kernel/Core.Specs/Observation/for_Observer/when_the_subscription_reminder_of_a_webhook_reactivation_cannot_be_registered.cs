// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_subscription_reminder_of_a_webhook_reactivation_cannot_be_registered : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        _validationUnavailable = false;
        await TickReactivation(TimeSpan.FromMinutes(1));
        _managerSilo.ReminderRegistry.Mock
            .Setup(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .ThrowsAsync(new InvalidOperationException("Reminder storage unavailable"));
        await DeliverRetries();
    }

    [Fact] void should_deliver_the_request_to_the_manager() => _deliveredRetries.ShouldEqual(1);
    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
    [Fact] void should_keep_the_reactivation_reminder() => ShouldKeepReactivationReminder();
}
