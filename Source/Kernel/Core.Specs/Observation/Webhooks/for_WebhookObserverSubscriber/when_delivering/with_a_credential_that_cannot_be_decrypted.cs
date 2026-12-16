// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Security;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookObserverSubscriber.when_delivering;

public class with_a_credential_that_cannot_be_decrypted : Specification
{
    const string Leak = "super-secret-ciphertext";
    IWebhookMediator _mediator;
    WebhookObserverSubscriber _subscriber;
    ObserverSubscriberResult _result;

    async Task Establish()
    {
        var silo = new TestKitSilo();
        var target = new WebhookTarget("https://receiver.example", new OAuthAuthorization("https://authority.example", "client", Leak), new Dictionary<string, string>());
        var definition = new WebhookDefinition("webhook", WebhookOwner.Client, "log", [], target);
        var state = Substitute.For<IStorage<WebhookDefinition>>();
        state.State = definition;
        silo.Options.StorageFactory = _ => state;
        var storage = Substitute.For<Storage.IStorage>();
        storage.GetEventStore("orders").Webhooks.Get("webhook").Returns(definition);
        var encryption = Substitute.For<IEncryption>();
        encryption.Decrypt(Arg.Any<string>()).Returns<string>(_ => throw new InvalidOperationException($"bad {Leak}"));
        _mediator = Substitute.For<IWebhookMediator>();
        silo.AddService(storage);
        silo.AddService(encryption);
        silo.AddService(_mediator);
        silo.AddService(Substitute.For<IEventGenerationRelease>());
        _subscriber = await silo.CreateGrainAsync<WebhookObserverSubscriber>(new ObserverSubscriberKey("webhook", "orders", "namespace", "log", "partition", string.Empty).ToString());
    }

    async Task Because() => _result = await _subscriber.OnNext("partition", [], new(null));

    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_expose_the_secret() => string.Join(' ', _result.ExceptionMessages).Contains(Leak).ShouldBeFalse();
    [Fact] void should_not_return_a_stack_trace() => _result.ExceptionStackTrace.ShouldEqual(string.Empty);
    [Fact] async Task should_not_deliver() => await _mediator.DidNotReceive().Deliver(Arg.Any<EventStoreName>(), Arg.Any<WebhookTarget>(), Arg.Any<Key>(), Arg.Any<IEnumerable<Concepts.Events.AppendedEvent>>(), Arg.Any<string?>(), Arg.Any<TimeSpan?>(), cancellationToken: Arg.Any<CancellationToken>());
}
