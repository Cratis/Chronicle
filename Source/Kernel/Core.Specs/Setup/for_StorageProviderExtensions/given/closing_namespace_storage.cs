// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.ObserverRouting;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Chronicle.Setup.for_StorageProviderExtensions.given;

internal static class closing_namespace_storage
{
    internal static ServiceProvider Build(INamespaceStateAdmission admission)
    {
        var services = new ServiceCollection();
        services.AddSelfBindings();
        var siloBuilder = Substitute.For<ISiloBuilder>();
        siloBuilder.Services.Returns(services);
        siloBuilder.Configuration.Returns(new ConfigurationBuilder().Build());
        siloBuilder.AddStorageProviders();
        services.Configure<ResilientStorageOptions>(ResilientGrainStorage.ResiliencePipelineKey, options => options.Retry.Delay = TimeSpan.Zero);
        services.AddLogging();
        services.AddSingleton(admission);
        services.AddSingleton(Substitute.For<INamespaceIncarnations>());
        services.AddSingleton(Substitute.For<IReservedEventSequenceIds>());
        services.AddSingleton(Substitute.For<IStorage>());
        services.AddSingleton(Substitute.For<IJobsStorage>());
        services.AddSingleton(Substitute.For<IObserverDefinitionsCacheClient>());
        services.AddSingleton(Substitute.For<IObserverRoutingClient>());

        // Self-bindings register MetricSet, which needs a meter this host does not have. It is optional for the providers.
        services.RemoveAll<MetricSet>();
        return services.BuildServiceProvider();
    }

    internal static INamespaceStateAdmission Refuse(EventStoreName store, EventStoreNamespaceName name)
    {
        var admission = Substitute.For<INamespaceStateAdmission>();
#pragma warning disable CA2012 // NSubstitute captures the configured call; each invocation returns a fresh value task.
        admission.Require(store, name).Returns(_ => ValueTask.FromException<NamespaceIncarnationId?>(new NamespaceClosing(name)));
#pragma warning restore CA2012
        return admission;
    }
}
