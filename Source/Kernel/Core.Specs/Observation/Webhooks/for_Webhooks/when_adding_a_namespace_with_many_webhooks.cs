// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.BroadcastChannel;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhooks;

public class when_adding_a_namespace_with_many_webhooks : Specification
{
    const int WebhookCount = 3;
    readonly TestKitSilo _silo = new();
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Func<NamespaceAdded, Task> _added;
    int _started;
    int _startedBeforeRelease;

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
        var observer = Substitute.For<IObserver>();
        observer.Subscribe<IWebhookObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref _started);
                return _release.Task;
            });
        _silo.AddProbe(_ => observer);
        _silo.StorageManager.GetStorage<WebhooksState>(typeof(Webhooks).FullName).State = new()
        {
            Webhooks = Enumerable.Range(0, WebhookCount).Select(index => new WebhookDefinition(
                $"hook-{index}",
                WebhookOwner.Kernel,
                EventSequenceId.Log,
                ["event"],
                new("https://receiver.example/hook", WebhookAuthorization.None, new Dictionary<string, string>()))).ToArray()
        };
        var manager = await _silo.CreateGrainAsync<Webhooks>("orders");
        var channel = Substitute.For<IBroadcastChannelSubscription>();
        channel.ChannelId.Returns(ChannelId.Create("namespaces", "orders"));
        channel.When(_ => _.Attach(Arg.Any<Func<NamespaceAdded, Task>>(), Arg.Any<Func<Exception, Task>>())).Do(call => _added = call.Arg<Func<NamespaceAdded, Task>>());
        await manager.OnSubscribed(channel);
    }

    async Task Because()
    {
        var pending = _added(new("orders", "tenant9"));
        _startedBeforeRelease = _started;
        _release.SetResult();
        await pending;
    }

    [Fact] void should_start_only_the_configured_number_of_subscriptions() => _startedBeforeRelease.ShouldEqual(2);
    [Fact] void should_subscribe_all_webhooks() => _started.ShouldEqual(WebhookCount);
}
