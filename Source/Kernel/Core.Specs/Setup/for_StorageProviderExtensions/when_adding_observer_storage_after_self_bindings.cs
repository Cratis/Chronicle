// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Namespaces;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Storage;

namespace Cratis.Chronicle.Setup.for_StorageProviderExtensions;

public class when_adding_observer_storage_after_self_bindings : Specification
{
    ServiceCollection _services;
    ServiceProvider _provider;

    void Establish()
    {
        _services = new();
        _services.AddSelfBindings();
        _services.AddLogging();
        _services.AddOptions<ChronicleOptions>();
        _services.AddSingleton(Substitute.For<Storage.IStorage>());
        _services.AddSingleton(Substitute.For<INamespaceStateAdmission>());
    }

    void Because()
    {
        var siloBuilder = Substitute.For<ISiloBuilder>();
        siloBuilder.Services.Returns(_services);
        siloBuilder.Configuration.Returns(new ConfigurationBuilder().Build());
        siloBuilder.AddStorageProviders();
        _services.AddChronicleMeters();
        _provider = _services.BuildServiceProvider();
    }

    [Fact] void should_resolve_the_metric_set() => _provider.GetRequiredService<MetricSet>().ShouldNotBeNull();
    [Fact] void should_resolve_the_observer_storage_provider() => _provider.GetRequiredKeyedService<IGrainStorage>(WellKnownGrainStorageProviders.ObserverState).ShouldNotBeNull();

    void Destroy() => _provider?.Dispose();
}
