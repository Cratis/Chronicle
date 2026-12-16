// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_definition_is_reverted_after_an_unfinished_change : given.a_webhook_grain_with_replay_on_definition_change
{
    INotifyWebhookDefinitionsChanged _subscriber;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        _subscriber = Substitute.For<INotifyWebhookDefinitionsChanged>();
        await _grain.SubscribeDefinitionsChanged(_subscriber);

        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>()).Returns(call =>
            new WebhookDefinitionComparisonResult(
                call.ArgAt<WebhookDefinition>(1).Target.Url != call.ArgAt<WebhookDefinition>(2).Target.Url
                    ? WebhookDefinitionCompareResult.Different
                    : WebhookDefinitionCompareResult.Same,
                new(true, false, false, false, false, false, false, false)));

        // The change is stored and subscribers are told, then finishing it fails; the caller then reverts.
        var calls = 0;
        _namespacesGrain.GetAll().Returns(_ => ++calls == 1 ? Task.FromException<IEnumerable<EventStoreNamespaceName>>(new TimeoutException()) : Task.FromResult<IEnumerable<EventStoreNamespaceName>>([new("namespace")]));
        await Catch.Exception(() => _grain.SetDefinition(_definition));
        _subscriber.ClearReceivedCalls();
    }

    async Task Because() => await _grain.SetDefinition(_previousDefinition);

    [Fact] void should_notify_subscribers_again() => _subscriber.Received(1).OnWebhookDefinitionsChanged();
}
