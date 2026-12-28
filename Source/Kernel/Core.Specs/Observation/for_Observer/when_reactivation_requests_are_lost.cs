// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_reactivation_requests_are_lost : given.a_gone_retired_webhook_with_a_manager
{
    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        await TickReactivation(TimeSpan.FromMinutes(1));
        await TickReactivation(TimeSpan.FromMinutes(2));
        await TickReactivation(TimeSpan.FromMinutes(8));
    }

    [Fact] void should_ask_again_on_every_tick() => _retries.Count.ShouldEqual(3);
    [Fact] void should_ask_for_the_retired_lifecycle() =>
        _retries.Distinct().Single().ShouldEqual(((WebhookId)_observerId.Value, _observerKey.Namespace, _stateStorage.State.AlertLifecycleId));
    [Fact] void should_keep_the_reminder() => ShouldKeepReactivationReminder();
    [Fact] void should_double_the_delay() => ShouldSchedule(TimeSpan.FromMinutes(4));
    [Fact] void should_cap_the_delay() => ShouldSchedule(TimeSpan.FromMinutes(10));
}
