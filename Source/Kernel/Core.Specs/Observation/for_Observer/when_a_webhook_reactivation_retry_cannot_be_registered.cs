// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_webhook_reactivation_retry_cannot_be_registered : given.a_gone_retired_webhook_with_a_manager
{
    readonly InvalidOperationException _failure = new("Reminder storage unavailable");
    Exception _error;

    void Establish() => _silo.ReminderRegistry.Mock
        .Setup(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), _reminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
        .ThrowsAsync(_failure);

    async Task Because()
    {
        _validationUnavailable = true;
        _error = await Catch.Exception(async () => await Reregister());
    }

    [Fact] void should_fail_the_registration() => _error.ShouldBeSame(_failure);
    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
}
