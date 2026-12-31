// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Storage;
using Polly;
using Polly.Registry;
using Polly.Telemetry;

namespace Orleans.Hosting;

/// <summary>
/// Defines extensions for <see cref="ISiloBuilder"/> for configuring storage providers.
/// </summary>
public static class StorageProviderExtensions
{
    /// <summary>
    /// Add storage providers to the silo.
    /// </summary>
    /// <param name="builder">The <see cref="ISiloBuilder"/> to add to.</param>
    /// <returns><see cref="ISiloBuilder"/> for continuation.</returns>
    public static ISiloBuilder AddStorageProviders(this ISiloBuilder builder)
    {
        // Based on https://devblogs.microsoft.com/dotnet/building-resilient-cloud-services-with-dotnet-8/#custom-resilience-pipeline-and-dynamic-reloads
        builder.Services.Configure<ResilientStorageOptions>(
            ResilientGrainStorage.ResiliencePipelineKey,
            builder.Configuration.GetSection(ConfigurationPath.Combine("Chronicle", "ResilientStorage")));
        builder.Services.AddResiliencePipeline(ResilientGrainStorage.ResiliencePipelineKey, static (builder, context) =>
        {
            context.EnableReloads<ResilientStorageOptions>(ResilientGrainStorage.ResiliencePipelineKey);
            var options = context.GetOptions<ResilientStorageOptions>(ResilientGrainStorage.ResiliencePipelineKey);

            // Do not retry deterministic storage refusals or a save that might already have committed.
            options.Retry.ShouldHandle = new PredicateBuilder().Handle<Exception>(exception =>
                exception is not OperationCanceledException and not ObserverKernelBelowDowngradeFloor and not ObserverKeyDoesNotMatchDefinition
                    and not InconsistentStateException and not ObserverStateSaveOutcomeUnknown
                    and not NamespaceCommitRejected and not NamespaceCommitOutcomeUnknown and not NamespaceIncarnationRequiresReactivation
                    and not NamespaceCommitNotSupported and not NamespaceClosing and not NamespaceRecoveryRequired);
            builder.AddRetry(options.Retry);

            // Admission is per attempt and does not consume its timeout.
            builder.AddStrategy(_ => new StorageConcurrencyStrategy(context.ServiceProvider.GetRequiredService<StorageConcurrencyGate>()));
            builder.AddTimeout(options.Timeout);

            var telemetryOptions = new TelemetryOptions(context.GetOptions<TelemetryOptions>())
            {
                SeverityProvider = ev =>
                {
                    if (options.ResilienceEventSeverities.TryGetValue(ev.Event.EventName, out var severity))
                    {
                        return severity;
                    }

                    return ev.Event.Severity;
                }
            };
            builder.ConfigureTelemetry(telemetryOptions);
        });

        builder.ConfigureServices(services =>
        {
            services.AddSingleton(serviceProvider => new StorageConcurrencyGate(
                serviceProvider.GetRequiredService<IOptionsMonitor<ResilientStorageOptions>>().Get(ResilientGrainStorage.ResiliencePipelineKey).MaxConcurrentOperations));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Namespaces, CreateResilientStorageFor<Cratis.Chronicle.Namespaces.NamespacesStateStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.EventSequences, CreateResilientStorageFor<Cratis.Chronicle.EventSequences.EventSequencesStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ObserverDefinitions, CreateResilientStorageFor<Cratis.Chronicle.Observation.ObserverDefinitionGrainStorageProvider>);
            services.AddSingleton(serviceProvider => new ObserverStateGrainStorageProvider(
                serviceProvider.GetRequiredService<IStorage>(),
                serviceProvider.GetRequiredService<ILogger<ObserverStateGrainStorageProvider>>(),
                serviceProvider.GetService<MetricSet>()));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ObserverState, CreateAdmittedResilientStorageFor<ObserverStateGrainStorageProvider>(NamespaceGrainScopes.Observer));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.FailedPartitions, CreateAdmittedResilientStorageFor<Cratis.Chronicle.Observation.FailedPartitionGrainStorageProvider>(NamespaceGrainScopes.Observer));
            services.AddKeyedSingleton(Cratis.Choreography.WellKnownGrainStorageProviders.Jobs, CreateAdmittedResilientStorageFor<Cratis.Choreography.Jobs.JobGrainStorageProvider>(NamespaceGrainScopes.Job));

            // Registered by hand: from Cratis.Choreography 2.14 the provider also has a constructor that takes the write
            // deadline as a TimeSpan, and with two constructors the self-binding convention no longer registers it.
            services.AddSingleton(serviceProvider => new Cratis.Choreography.Jobs.JobStepGrainStorageProvider(
                serviceProvider.GetRequiredService<Cratis.Choreography.Storage.IJobsStorage>()));
            services.AddKeyedSingleton(Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps, CreateAdmittedResilientStorageFor<Cratis.Choreography.Jobs.JobStepGrainStorageProvider>(NamespaceGrainScopes.JobStep));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Recommendations, CreateAdmittedResilientStorageFor<Cratis.Chronicle.Recommendations.RecommendationGrainStorageProvider>(NamespaceGrainScopes.Recommendation));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Projections, CreateResilientStorageFor<Cratis.Chronicle.Projections.ProjectionDefinitionStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ProjectionsManager, CreateResilientStorageFor<Cratis.Chronicle.Projections.ProjectionsManagerStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Webhooks, CreateResilientStorageFor<Cratis.Chronicle.Observation.Webhooks.WebhookDefinitionStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.WebhooksManager, CreateResilientStorageFor<Cratis.Chronicle.Observation.Webhooks.WebhooksStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.WebhookSigningKeys, CreateResilientStorageFor<Cratis.Chronicle.Observation.Webhooks.Signing.WebhookSigningKeyRingStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.EventStoreSubscriptionsManager, CreateResilientStorageFor<Cratis.Chronicle.Observation.EventStoreSubscriptions.EventStoreSubscriptionsManagerStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ProjectionFutures, CreateAdmittedResilientStorageFor<Cratis.Chronicle.Projections.ProjectionFuturesStorageProvider>(NamespaceGrainScopes.ProjectionFutures));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Reducers, CreateResilientStorageFor<Cratis.Chronicle.Observation.Reducers.Clients.ReducerDefinitionStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Constraints, CreateResilientStorageFor<Cratis.Chronicle.Events.Constraints.ConstraintsStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ReadModels, CreateResilientStorageFor<Cratis.Chronicle.ReadModels.ReadModelDefinitionStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ReadModelsManager, CreateResilientStorageFor<Cratis.Chronicle.ReadModels.ReadModelsManagerStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.ReadModelReplayManager, CreateAdmittedResilientStorageFor<Cratis.Chronicle.ReadModels.ReadModelReplayManagerStorageProvider>(NamespaceGrainScopes.ReadModelReplayManager));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.EventSeeding, CreateAdmittedResilientStorageFor<Cratis.Chronicle.Seeding.EventSeedingGrainStorageProvider>(NamespaceGrainScopes.EventSeeding));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.Imports, CreateAdmittedResilientStorageFor<Cratis.Chronicle.Imports.ImportGrainStorageProvider>(NamespaceGrainScopes.Imports));
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.DataProtectionKeys, CreateResilientStorageFor<Cratis.Chronicle.Security.DataProtectionKeysStorageProvider>);
            services.AddKeyedSingleton(WellKnownGrainStorageProviders.System, CreateResilientStorageFor<Cratis.Chronicle.Sys.SystemStorageProvider>);
        });

        return builder;
    }

#pragma warning disable CA1859
    static IGrainStorage CreateResilientStorageFor<TStorage>(IServiceProvider serviceProvider, object? context)
#pragma warning restore CA1859
        where TStorage : class, IGrainStorage
        => new ResilientGrainStorage(
            serviceProvider.GetRequiredService<TStorage>(),
            serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>(),
            serviceProvider.GetRequiredService<StorageConcurrencyGate>());

    static Func<IServiceProvider, object?, IGrainStorage> CreateAdmittedResilientStorageFor<TStorage>(
        Func<GrainId, (EventStoreName Store, EventStoreNamespaceName Namespace)?> scopeOf)
        where TStorage : class, IGrainStorage => (serviceProvider, _) => new ResilientGrainStorage(
            new NamespaceAdmittingGrainStorage(
                serviceProvider.GetRequiredService<TStorage>(),
                serviceProvider.GetRequiredService<INamespaceStateAdmission>(),
                scopeOf),
            serviceProvider.GetRequiredService<ResiliencePipelineProvider<string>>(),
            serviceProvider.GetRequiredService<StorageConcurrencyGate>());
}
