// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Setup.Serialization;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Chronicle.Observation.for_ObserverService.when_flushing;

public class and_only_another_partition_failed : Specification
{
    readonly ObserverDetails _observer = new(new("observer", "store", "namespace", "event-log"), ObserverType.Projection);
    IHost _host = null!;
    Exception? _failure;

    async Task Establish()
    {
        var handler = Substitute.For<ICanHandleCatchupForObserver>();
        handler.FlushFor(_observer).Returns(new BulkFlushResult(new BulkWindowId(Guid.NewGuid()), [new("another-partition", 2UL)]));
        var handlers = Substitute.For<IInstancesOf<ICanHandleCatchupForObserver>>();
        handlers.GetEnumerator().Returns(_ => new[] { handler }.AsEnumerable().GetEnumerator());

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        _host = new HostBuilder().UseOrleans(silo =>
        {
            silo.ConfigureSerialization();
            silo.UseLocalhostClustering(port, 0, serviceId: Guid.NewGuid().ToString(), clusterId: Guid.NewGuid().ToString());
            silo.AddReplayStateManagement();
            silo.ConfigureServices(services =>
            {
                services.AddSingleton(handlers);
                services.AddSingleton(Substitute.For<IExpandoObjectConverter>());
                services.AddSingleton(Substitute.For<IStorage>());
                services.AddSingleton(Substitute.For<IInstancesOf<ICanHandleReplayForObserver>>());
                services.AddSingleton(Substitute.For<IShutdownDrainBudget>());
            });
        }).Build();
        await _host.StartAsync();
    }

    async Task Because() => _failure = await Catch.Exception(() => _host.Services.GetRequiredService<IObserverServiceClient>().FlushAllFor(_observer, false));

    [Fact] void should_not_confirm_the_window() => _failure.ShouldBeOfExactType<ObserverFlushFailed>();

    async Task Destroy()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}
