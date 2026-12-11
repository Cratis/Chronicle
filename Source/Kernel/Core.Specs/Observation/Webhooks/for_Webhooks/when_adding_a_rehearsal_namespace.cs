// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.BroadcastChannel;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhooks;

public class when_adding_a_rehearsal_namespace : Specification
{
    readonly TestKitSilo _silo = new();
    Func<NamespaceAdded, Task> _added;
    IObserver _observer;

    async Task Establish()
    {
        var admission = Substitute.For<ISubscriptionAdmission>();
        admission.Limit.Returns(2);
        _silo.AddService(admission);
        _silo.AddService(Substitute.For<ILocalSiloDetails>());
        _silo.AddService(NullLogger<Webhooks>.Instance);
        _silo.AddProbe(_ => Substitute.For<IWebhook>());
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetAll().Returns(Array.Empty<EventStoreNamespaceName>());
        _silo.AddProbe(_ => namespaces);
        _observer = Substitute.For<IObserver>();
        _silo.AddProbe(_ => _observer);
        _silo.StorageManager.GetStorage<WebhooksState>(typeof(Webhooks).FullName).State = new()
        {
            Webhooks =
            [
                new WebhookDefinition(
                    "hook",
                    WebhookOwner.Kernel,
                    EventSequenceId.Log,
                    ["event"],
                    new("https://receiver.example/hook", WebhookAuthorization.None, new Dictionary<string, string>()))
            ]
        };
        var manager = await _silo.CreateGrainAsync<Webhooks>("orders");
        var channel = Substitute.For<IBroadcastChannelSubscription>();
        channel.ChannelId.Returns(ChannelId.Create("namespaces", "orders"));
        channel.When(_ => _.Attach(Arg.Any<Func<NamespaceAdded, Task>>(), Arg.Any<Func<Exception, Task>>())).Do(call => _added = call.Arg<Func<NamespaceAdded, Task>>());
        await manager.OnSubscribed(channel);
    }

    Task Because() => _added(new("orders", BranchScope.ForRehearsal("tenant9", "Staging").ScopedNamespace));

    [Fact] void should_not_call_webhooks_from_the_rehearsal() => _observer.DidNotReceiveWithAnyArgs().Subscribe<IWebhookObserverSubscriber>(default!, default!, default!);
}
