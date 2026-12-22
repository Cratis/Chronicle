// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_webhook_changes_while_its_target_is_being_validated_for_reactivation : given.a_gone_retired_webhook_with_a_manager
{
    readonly TaskCompletionSource _validating = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<WebhookTargetValidation> _validation = new(TaskCreationOptions.RunContinuationsAsynchronously);

    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        _webhookTargetPolicy.EvaluateForDelivery(Arg.Any<string>(), Arg.Any<EventStoreName?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _validating.TrySetResult();
                return _validation.Task;
            });
        _appendedEventsQueues.ClearReceivedCalls();

        var tick = TickReactivation(TimeSpan.FromMinutes(1));
        await _validating.Task;
        _eventStoreStorage.Webhooks.Get(Arg.Any<WebhookId>()).Returns(_definition with { EventTypes = ["Event1"] });
        _validation.SetResult(WebhookTargetValidation.Allowed);
        await tick;
    }

    [Fact] void should_keep_the_retirement() => _stateStorage.State.WebhookRetirement.ShouldNotBeNull();
    [Fact] async Task should_not_stay_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_arm_the_retry_again_at_the_minimum_delay() =>
        _silo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), _reminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1)), Times.Exactly(2));
    [Fact] void should_not_establish_live_delivery() => _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
}
