// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reactivation_reminder_from_an_earlier_retirement_arrives : given.a_gone_retired_webhook_with_a_manager
{
    static readonly WebhookRetirement _laterFault = new("https://receiver.example", DateTimeOffset.UnixEpoch.AddDays(1));

    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        _validationUnavailable = false;
        await Reregister();

        var context = new PartitionFailureContext(WebhookDeliveryFailurePolicy.ParkPartition)
        {
            WebhookGone = new(_stateStorage.State.AlertLifecycleId, _laterFault)
        };
        await _observer.PartitionFailed("partition", 42UL, ["410"], string.Empty, FailureKind.Handling, null, null, context);

        _appendedEventsQueues.ClearReceivedCalls();
        await TickReactivation(TimeSpan.FromMinutes(1));
    }

    [Fact] void should_keep_the_later_retirement() => _stateStorage.State.WebhookRetirement.ShouldEqual(_laterFault);
    [Fact] void should_remove_the_stale_reminder() => ShouldRemoveReactivationReminder();
    [Fact] void should_not_ask_the_manager() => _retries.ShouldBeEmpty();
    [Fact] void should_not_establish_live_delivery() => _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
    [Fact] void should_not_deliver_anything() => _delivered.ShouldBeEmpty();
}
