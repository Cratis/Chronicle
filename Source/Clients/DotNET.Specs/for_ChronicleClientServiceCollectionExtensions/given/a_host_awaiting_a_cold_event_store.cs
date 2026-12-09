// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.for_ChronicleClientServiceCollectionExtensions.given;

public class a_host_awaiting_a_cold_event_store : Specification
{
    protected static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    protected readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventStoreNamespaceName _tenant;
    ServiceProvider _provider;
    ChronicleClient _client;

    void Establish()
    {
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        connection.Lifecycle.Returns(Substitute.For<IConnectionLifecycle>());
        ((IChronicleServicesAccessor)connection).Services.Returns(Substitute.For<IServices>());
        connection.Connect().Returns(_connected.Task);
        _client = new ChronicleClient(connection, new ChronicleOptions { AutoDiscoverAndRegister = false });

        var resolver = Substitute.For<IEventStoreNamespaceResolver>();
        resolver.Resolve().Returns(_ => _tenant);

        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new ChronicleClientOptions()));
        services.AddLogging();
        services.AddCratisChronicleClient();
        services.AddSingleton<IChronicleClient>(_client);
        services.AddSingleton(resolver);
        _provider = services.BuildServiceProvider();
    }

    void Destroy()
    {
        _connected.TrySetResult();
        _provider.Dispose();
        _client.Dispose();
    }

    protected IServiceScope CreateScope(EventStoreNamespaceName tenant, out IEventStoreAccessor accessor)
    {
        _tenant = tenant;
        var scope = _provider.CreateScope();
        accessor = scope.ServiceProvider.GetRequiredService<IEventStoreAccessor>();
        return scope;
    }

    protected static Task<Task<IEventStore>> StartOpen(IEventStoreAccessor accessor, CancellationToken cancellationToken = default) =>
        Task.Factory.StartNew(() => accessor.GetEventStore(cancellationToken), CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default)
            .WaitAsync(Deadline);
}
