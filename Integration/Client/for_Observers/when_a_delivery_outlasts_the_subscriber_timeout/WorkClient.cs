// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout;

/// <summary>
/// A client with its own gRPC connection to the kernel container and one observer, so stopping it closes a real connection.
/// </summary>
public sealed class WorkClient : IDisposable
{
    readonly ChronicleClient _client;
    readonly object _observer;

    WorkClient(ChronicleClient client, IEventStore store, object observer)
    {
        _client = client;
        _observer = observer;
        Store = store;
    }

    public IEventStore Store { get; }

    public static async Task<WorkClient> Connect(ChronicleFixture fixture, string eventStore, object observer)
    {
        var client = new ChronicleClient(
            new ChronicleOptions
            {
                ConnectionString = new ChronicleConnectionString($"chronicle://localhost:{fixture.KernelGrpcHostPort}/?skipTlsValidation=true"),
                AutoDiscoverAndRegister = false,
                DefaultSinkTypeId = fixture.Options.StorageProvider == ChronicleStorageProvider.MongoDB ? WellKnownSinkTypes.MongoDB : WellKnownSinkTypes.SQL
            },
            artifactsProvider: new Artifacts(observer.GetType()),
            serviceProvider: new ObserverProvider(observer));
        try
        {
            return new(client, await client.GetEventStore(eventStore).WaitAsync(TimeSpan.FromSeconds(60)), observer);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task Subscribe()
    {
        await Store.DiscoverAll();
        await Store.RegisterAll();
    }

    /// <summary>
    /// Waits until the observer is active, so that the next event is delivered live and not by a catch-up.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task WaitTillActive() => _observer is WorkReactor
        ? Store.Reactors.GetHandlerFor<WorkReactor>().WaitTillActive(TimeSpan.FromSeconds(60))
        : Store.Reducers.GetHandlerFor<WorkReducer>().WaitTillActive(TimeSpan.FromSeconds(60));

    public async Task<FailedPartition[]> GetFailedPartitions() =>
        [.. await Store.FailedPartitions.GetFailedPartitionsFor(_observer is WorkReactor ? WorkReactor.Id : WorkReducer.Id)];

    public void Dispose() => _client.Dispose();

    sealed class Artifacts(Type observer) : DefaultClientArtifactsProvider(new NoAssemblies())
    {
        public override IEnumerable<Type> EventTypes => [typeof(WorkRequested)];
        public override IEnumerable<Type> Reactors => observer == typeof(WorkReactor) ? [observer] : [];
        public override IEnumerable<Type> Reducers => observer == typeof(WorkReducer) ? [observer] : [];
    }

    sealed class NoAssemblies : ICanProvideAssembliesForDiscovery
    {
        public IEnumerable<Assembly> Assemblies => [];
        public IEnumerable<Type> DefinedTypes => [];

        public void Initialize()
        {
        }
    }

    /// <summary>
    /// Hands out the observer instance; everything else is created the way a client without a service provider does it.
    /// </summary>
    /// <param name="observer">The observer.</param>
    sealed class ObserverProvider(object observer) : DefaultServiceProvider, IServiceProvider
    {
        object? IServiceProvider.GetService(Type serviceType) => serviceType == observer.GetType() ? observer : GetService(serviceType);
    }
}
