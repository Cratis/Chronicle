// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class with_only_authorization_added : given.a_webhook_grain_with_replay_on_definition_change
{
    INotifyWebhookDefinitionsChanged _subscriber;

    async Task Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.GetEventStore(Arg.Any<EventStoreName>()).Webhooks.Has(Arg.Any<WebhookId>()).Returns(true);
        var realComparer = new WebhookDefinitionComparer(storage, new ObjectComparer(), NullLogger<WebhookDefinitionComparer>.Instance);
        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(call => realComparer.Compare(call.Arg<WebhookKey>(), call.ArgAt<WebhookDefinition>(1), call.ArgAt<WebhookDefinition>(2)));
        _subscriber = Substitute.For<INotifyWebhookDefinitionsChanged>();
        await _grain.SubscribeDefinitionsChanged(_subscriber);
        _definition = _previousDefinition with { Target = _previousDefinition.Target with { Authorization = new BasicAuthorization("user", "value") } };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_persist_and_notify_without_replay_or_recommendations(bool replay)
    {
        _options.Value.Returns(new ChronicleOptions { Observers = new Observers { ReplayOnDefinitionChange = replay } });
        await _grain.SetDefinition(_definition);
        (await _grain.GetDefinition()).Target.Authorization.IsT0.ShouldBeTrue();
        await _subscriber.Received(1).OnWebhookDefinitionsChanged();
        await _namespacesGrain.DidNotReceive().GetAll();
        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    }
}
