// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_webhook_probe_returns_gone : given.a_webhook_ready_to_probe
{
    WebhookRetirement _retirement;

    void Establish()
    {
        _retirement = new("https://receiver.example", _now);
        _webhook.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "410") with
            {
                FailurePolicy = WebhookDeliveryFailurePolicy.ParkPartition,
                WebhookGone = new(_stateStorage.State.AlertLifecycleId, _retirement)
            });
    }

    async Task Because()
    {
        await Tick();
        await _observer.Handle("another-partition", [_event]);
        _now += TimeSpan.FromDays(1);
        await Tick();
        await Crash();
        _observerAlerts.ClearReceivedCalls();
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    [Fact] void should_stay_retired_on_restart() => _stateStorage.State.AlertDisposition.ShouldEqual(AlertDisposition.Retired);
    [Fact] void should_not_dispatch_live_events_or_probe_again() => _webhook.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserverSubscriber.OnNext)).ShouldEqual(1);
    [Fact] Task should_report_the_retained_fault_after_restart() => _observerAlerts.Received().Reconcile(
        Arg.Is<ObserverAlertSnapshot>(snapshot => snapshot.Disposition == AlertDisposition.Retired && snapshot.WebhookRetirement == _retirement));
}
