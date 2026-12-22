// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reactivation_request_fails_in_the_manager : given.a_gone_retired_webhook_with_a_manager
{
    Exception _error;
    bool _faultReached;

    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        await TickReactivation(TimeSpan.FromMinutes(1));
        _webhookTargetPolicy.EvaluateForDelivery(Arg.Any<string>(), Arg.Any<EventStoreName?>(), Arg.Any<CancellationToken>())
            .Returns<Task<WebhookTargetValidation>>(_ =>
            {
                _faultReached = true;
                throw new InvalidOperationException("Validation failed");
            });
        _error = await Catch.Exception(async () => await DeliverRetries());
    }

    [Fact] void should_deliver_one_request_to_the_manager() => _deliveredRetries.ShouldEqual(1);
    [Fact] void should_reach_the_fault() => _faultReached.ShouldBeTrue();
    [Fact] void should_contain_the_failure() => _error.ShouldBeNull();
    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
    [Fact] void should_keep_the_reminder() => ShouldKeepReactivationReminder();
}
