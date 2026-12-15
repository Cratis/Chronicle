// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Security;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookObserverSubscriber.given;

public abstract class a_subscriber_with_a_stored_credential : Specification
{
    protected IWebhookMediator _mediator;
    protected WebhookObserverSubscriber _subscriber;
    protected WebhookTarget _delivered;

    protected abstract WebhookAuthorization Stored { get; }

    async Task Establish()
    {
        var silo = new TestKitSilo();

        // The grain snapshot is stale: it still points at the previous receiver.
        var snapshot = new WebhookDefinition("webhook", WebhookOwner.Client, "log", [], new WebhookTarget("https://old.example", WebhookAuthorization.None, new Dictionary<string, string>()));
        var committed = new WebhookDefinition("webhook", WebhookOwner.Client, "log", [], new WebhookTarget("https://receiver.example", Stored, new Dictionary<string, string>()));
        var state = Substitute.For<IStorage<WebhookDefinition>>();
        state.State = snapshot;
        silo.Options.StorageFactory = _ => state;
        var storage = Substitute.For<Storage.IStorage>();
        storage.GetEventStore("orders").Webhooks.Get("webhook").Returns(committed);
        var encryption = Substitute.For<IEncryption>();
        encryption.Decrypt(Arg.Any<string>()).Returns(call => $"plain({call.Arg<string>()})");
        _mediator = Substitute.For<IWebhookMediator>();
        _mediator.Deliver((EventStoreName)"orders", Arg.Any<WebhookTarget>(), Arg.Any<Key>(), Arg.Any<IEnumerable<Concepts.Events.AppendedEvent>>(), Arg.Any<string?>(), Arg.Any<TimeSpan?>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new WebhookDeliveryResult(Concepts.Events.EventSequenceNumber.Unavailable))
            .AndDoes(call => _delivered = call.ArgAt<WebhookTarget>(1));
        silo.AddService(storage);
        silo.AddService(encryption);
        silo.AddService(Substitute.For<IOAuthClient>());
        silo.AddService(_mediator);
        silo.AddService(Substitute.For<IEventGenerationRelease>());
        _subscriber = await silo.CreateGrainAsync<WebhookObserverSubscriber>(new ObserverSubscriberKey("webhook", "orders", "namespace", "log", "partition", string.Empty).ToString());
    }

    async Task Because() => await _subscriber.OnNext("partition", [], new(null));
}
