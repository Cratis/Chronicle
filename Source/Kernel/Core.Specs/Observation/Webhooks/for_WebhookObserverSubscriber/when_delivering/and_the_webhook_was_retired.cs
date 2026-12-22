// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookObserverSubscriber.when_delivering;

public class and_the_webhook_was_retired : given.a_webhook_delivery
{
    void Establish() => _storage.GetEventStore("store").GetNamespace("namespace").Observers.Get("webhook").Returns(new ObserverState
    {
        Identifier = "webhook",
        AlertDisposition = AlertDisposition.Retired,
        WebhookRetirement = new("https://example.com", DateTimeOffset.UnixEpoch)
    });

    async Task Because() => _deliveryResult = await _subscriber.OnNext(_partition, _events, _context, CancellationToken.None);

    [Fact] void should_prevent_a_queued_delivery_without_acknowledging_events()
    {
        _receiver.Payloads.ShouldBeEmpty();
        _deliveryResult.State.ShouldEqual(ObserverSubscriberState.Disconnected);
        _deliveryResult.HandledAnyEvents.ShouldBeFalse();
    }
}
