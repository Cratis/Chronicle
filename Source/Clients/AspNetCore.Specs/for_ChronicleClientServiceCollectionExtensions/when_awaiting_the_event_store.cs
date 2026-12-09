// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.for_ChronicleClientServiceCollectionExtensions;

public class when_awaiting_the_event_store : given.a_host_resolving_the_event_store
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    static readonly EventStoreNamespaceName _expectedNamespace = "namespace-y";
    IChronicleClient _client;
    IEventStoreAccessor _accessor;
    IEventStore _store;

    async Task Because()
    {
        using var scope = _provider.CreateScope();
        _client = scope.ServiceProvider.GetRequiredService<IChronicleClient>();
        _accessor = scope.ServiceProvider.GetRequiredService<IEventStoreAccessor>();
        _store = await _accessor.GetEventStore().WaitAsync(_deadline);
    }

    [Fact]
    void should_use_the_resolved_namespace()
    {
        _accessor.Namespace.ShouldEqual(_expectedNamespace);
        _store.Namespace.ShouldEqual(_expectedNamespace);
    }

    [Fact] void should_ask_the_client_for_that_namespace() => _ = _client.Received().GetEventStore(Arg.Any<EventStoreName>(), _expectedNamespace);
}
