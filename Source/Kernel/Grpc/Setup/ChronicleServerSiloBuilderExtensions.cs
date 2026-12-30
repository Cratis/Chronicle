// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc;
using Cratis.Choreography.Hosting;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle;
using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.EventSequences.Placement;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Placement;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Patching;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Servers;
using Cratis.Chronicle.Services.Events.Constraints;
using Cratis.Chronicle.Services.Observation;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Setup.Execution;
using Cratis.Chronicle.Setup.Serialization;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Configuration;
using Orleans.Metadata;
using Orleans.Versions.Compatibility;
using Orleans.Versions.Selector;
using OrleansJobsOptions = Cratis.Choreography.Jobs.JobsOptions;

namespace Orleans.Hosting;

/// <summary>
/// Defines extensions for <see cref="ISiloBuilder"/> for configuring Chronicle in the current silo.
/// </summary>
public static class ChronicleServerSiloBuilderExtensions
{
    /// <summary>
    /// Add Chronicle to the silo. This enables running Chronicle in process in the same process as the silo.
    /// </summary>
    /// <param name="builder">The <see cref="ISiloBuilder"/> to add to.</param>
    /// <param name="configure">Optional delegate for configuring the <see cref="IChronicleBuilder"/>.</param>
    /// <returns><see cref="ISiloBuilder"/> for continuation.</returns>
    public static ISiloBuilder AddChronicleToSilo(this ISiloBuilder builder, Action<IChronicleBuilder>? configure = default)
    {
        ConfigureKernelInfrastructure(builder);
        builder.Services.TryAddSingleton<IEventContentDefaults, EventContentDefaults>();
        builder.Services.TryAddSingleton<IEventCompliance, EventCompliance>();
        builder.Services.TryAddSingleton<IReadModelsCompliance, ReadModelsCompliance>();
#if DEVELOPMENT
        builder.Services.TryAddSingleton<Cratis.Chronicle.Storage.Sinks.ISinkProvenanceCache, Cratis.Chronicle.Storage.Sinks.DevelopmentSinkProvenanceCache>();
#else
        builder.Services.TryAddSingleton<Cratis.Chronicle.Storage.Sinks.ISinkProvenanceCache, Cratis.Chronicle.Storage.Sinks.SinkProvenanceCache>();
#endif
        builder.Services.TryAddSingleton<IReadModelReadBindings, ReadModelReadBindings>();
        builder.Services.TryAddSingleton<IMaterializedReadModelStore, MaterializedReadModelStore>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.Storage.Sinks.ISinkConfigurations, Cratis.Chronicle.Sinks.SinkConfigurations>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.ReadModels.ISinkChangeReplays, Cratis.Chronicle.ReadModels.SinkChangeReplays>();
        builder.Services.TryAddSingleton<IEventTypeMigrations, EventTypeMigrations>();
        builder.Services.TryAddSingleton<IObserverSubscriberSelector, ObserverSubscriberSelector>();
        builder.Services.Replace(ServiceDescriptor.Singleton<NamespaceRemover, NamespaceRemover>());
        builder.Services.Replace(ServiceDescriptor.Singleton<INamespaceRemover>(services => services.GetRequiredService<NamespaceRemover>()));
        builder.Services.TryAddSingleton<INamespaceRemovalSteps>(services => services.GetRequiredService<NamespaceRemover>());
        builder
            .AddChronicleServicesAsInMemory()
            .AddPlacementDirector<ConnectedClientsPlacementStrategy, ConnectedClientsPlacementDirector>()
            .AddPlacementDirector<ServerInstancePlacementStrategy, ServerInstancePlacementDirector>()
            .AddPlacementDirector<ConnectedObserverPlacementStrategy, ConnectedObserverPlacementDirector>()
            .AddPlacementDirector<EventSequencePlacementStrategy, EventSequencePlacementDirector>()
            .AddPlacementDirector<ObserverPlacementStrategy, ObserverPlacementDirector>()
            .AddBroadcastChannel(WellKnownBroadcastChannelNames.NamespaceAdded, _ => _.FireAndForgetDelivery = true)
            .AddBroadcastChannel(WellKnownBroadcastChannelNames.ConstraintsChanged, _ => _.FireAndForgetDelivery = true)
            .AddReplayStateManagement()
            .AddEventTypesCacheInvalidation()
            .AddObserverDefinitionsCacheInvalidation()
            .AddObserverRouting()
            .AddEncryptionKeyCacheInvalidation()
            .AddStoreEntitlementsCache()
            .AddProjectionsService()
            .AddReminders()
            .AddStorageProviders()
            .AddWebhookObserverHttpClient()
            .AddExternalServiceHttpClient()
            .ConfigureSerialization();

        builder.Services.AddSingleton(sp => sp.GetRequiredService<IStorage>().System.Users);
        builder.Services.AddSingleton(sp => sp.GetRequiredService<IStorage>().System.Applications);
        builder.Services.TryAddSingleton<IBusySilos, BusySilos>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.Secrets.ISecretStore>(sp => new Cratis.Chronicle.Secrets.DatabaseSecretStore(
            sp.GetRequiredService<IStorage>(),
            sp.GetRequiredService<Cratis.Chronicle.Security.IEncryption>(),
            sp.GetService<TimeProvider>() ?? TimeProvider.System));
        builder.Services.TryAddSingleton<Cratis.Chronicle.Storage.Sinks.Overlays.ISnapshotBranches, Cratis.Chronicle.Branches.SnapshotBranches>();
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, ChronicleServerStartupTask>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILifecycleParticipant<ISiloLifecycle>, ProcessMemoryMetricsStartup>());
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, Cratis.Chronicle.Configuration.ShutdownStageTimings>();
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, Cratis.Chronicle.Compliance.EncryptionKeyFenceProtocol>();
        builder.Services.AddSingleton(sp => new Cratis.Chronicle.Storage.Compliance.EncryptionKeyErasureOptions
        {
            RevocationGrace = sp.GetRequiredService<IOptions<ChronicleOptions>>().Value.Compliance.Encryption.RevocationGrace,
            FenceTimeout = sp.GetRequiredService<IOptions<ChronicleOptions>>().Value.Compliance.Encryption.FenceTimeout
        });
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, AlertIncidentsMetricsOwnerKeeper>();
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, Cratis.Chronicle.Federation.FederationConsumerKeeper>();

        // One supervisor per silo, shared by every grain and by the silo lifecycle. It is registered explicitly, and replaces
        // what convention binding may have registered for the interface, so the lifecycle starts the instance the grains use.
        builder.Services.Replace(ServiceDescriptor.Singleton<Cratis.Chronicle.Supervision.SiloSupervisor, Cratis.Chronicle.Supervision.SiloSupervisor>());
        builder.Services.Replace(ServiceDescriptor.Singleton<Cratis.Chronicle.Supervision.ISiloSupervisor>(sp => sp.GetRequiredService<Cratis.Chronicle.Supervision.SiloSupervisor>()));
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>>(sp => sp.GetRequiredService<Cratis.Chronicle.Supervision.SiloSupervisor>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILifecycleParticipant<ISiloLifecycle>, Cratis.Chronicle.Observation.UnseenObserverRemoval>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILifecycleParticipant<ISiloLifecycle>, Cratis.Chronicle.Events.Constraints.ConstraintReindexReconciliation>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILifecycleParticipant<ISiloLifecycle>, Cratis.Chronicle.Imports.ImportRetention>());

        builder.Services.Replace(ServiceDescriptor.Singleton<ProjectionPipelineManager, ProjectionPipelineManager>());
        builder.Services.Replace(ServiceDescriptor.Singleton<IProjectionPipelineManager>(sp => sp.GetRequiredService<ProjectionPipelineManager>()));
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>>(sp => sp.GetRequiredService<ProjectionPipelineManager>());

        builder.Services.AddChronicleAdministratorAuthorization();
        builder.Services.AddChronicleDataProtection();
        builder.Services.AddChronicleMeters();
        var chronicleBuilder = new ChronicleBuilder(builder, builder.Services, builder.Configuration);
        configure?.Invoke(chronicleBuilder);
        return builder;
    }

    /// <summary>
    /// Add Chronicle services to the silo as in-memory versions rather than using gRPC when used internally.
    /// </summary>
    /// <param name="builder">The <see cref="ISiloBuilder"/> to add to.</param>
    /// <returns><see cref="ISiloBuilder"/> for continuation.</returns>
    public static ISiloBuilder AddChronicleServicesAsInMemory(this ISiloBuilder builder)
    {
        // The generated service implementations dispatch commands through the Arc ICommandPipeline - the
        // same pipeline the HTTP surface runs. A host that runs the full Arc setup has it already; one that
        // does not gets the Arc core services here - AddCratisArcCore rather than just the command services,
        // because the pipeline's validation filter needs the validator discovery it registers; a pipeline
        // without it would silently skip every validator. The Arc registrations do not guard against double
        // registration, so they are only added when the pipeline is absent.
        if (builder.Services.All(descriptor => descriptor.ServiceType != typeof(Cratis.Arc.Commands.ICommandPipeline)))
        {
            builder.Services.AddCratisArcCore();
        }

        // Opt in on the silo's provider, including when it reuses a fully configured Arc host.
        builder.Services.Configure<ArcOptions>(_ => _.Artifacts.Include(typeof(WellKnownServices).Assembly));
        builder.Services.TryAddSingleton<IConnectionReservationVerifier, ConnectionReservationVerifier>();
        builder.Services.TryAddSingleton(new InProcessKernelHost());
        builder.Services.TryAddSingleton<Cratis.Chronicle.Services.InProcessServicesLease>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.Services.RefusalLogThrottle>();
        builder.Services.AddSingleton<IServices>(sp =>
        {
            sp.GetRequiredService<Cratis.Chronicle.Services.InProcessServicesLease>().Publish(sp);
            var grainFactory = sp.GetRequiredService<IGrainFactory>();
            var storage = sp.GetRequiredService<IStorage>();
            var expandoObjectConverter = sp.GetRequiredService<IExpandoObjectConverter>();
            var jsonSerializerOptions = sp.GetRequiredService<JsonSerializerOptions>();

            // The generated implementations declare their dependencies through their primary constructors,
            // which change whenever the generator's dispatch shape does. Constructing them through
            // ActivatorUtilities keeps this composition from repeating - and drifting from - those
            // constructor signatures. Projections is hand-authored rather than generated, but its
            // constructor is just as free to grow a dependency (it did, for compliance release in preview),
            // so it is built the same way rather than as a manual `new` that has to be kept in sync by hand.
            var projections = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Projections.Projections>(sp);

            var services = new Cratis.Chronicle.Contracts.Services(
                new Cratis.Chronicle.Services.Compliance.ComplianceService(
                    grainFactory,
                    sp.GetRequiredService<IJsonSchemaMetadataManager>(),
                    sp.GetRequiredService<ILogger<Cratis.Chronicle.Services.Compliance.ComplianceService>>(),
                    sp.GetRequiredService<Cratis.Chronicle.Services.Compliance.ComplianceAuthorization>()),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.EventStores.EventStores>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Namespaces.Namespaces>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Recommendations.Recommendations>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Patterns.Patterns>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Identities.Identities>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Sequences.EventSequences>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.EventTypes.EventTypes>(sp),
                new Constraints(grainFactory),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Observation.Observers>(sp),
                new FailedPartitions(storage),
                CreateReactors(sp, grainFactory, jsonSerializerOptions),
                CreateReducers(sp, grainFactory, expandoObjectConverter, jsonSerializerOptions),
                projections,
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Observation.Webhooks.Webhooks>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.ExternalServices.ExternalServices>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Captures.Captures>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions>(sp),
                new Cratis.Chronicle.Services.ReadModels.ReadModels(grainFactory, storage, sp.GetRequiredService<IReadModelReadBindings>(), expandoObjectConverter, sp.GetRequiredService<IReducerMediator>(), sp.GetRequiredService<Cratis.Chronicle.Projections.IProjectionChangesetMediator>(), sp.GetRequiredService<ILocalSiloDetails>(), sp.GetRequiredService<IReadModelsCompliance>(), sp.GetRequiredService<IMaterializedReadModelStore>(), jsonSerializerOptions, sp.GetRequiredService<Cratis.Chronicle.Namespaces.INamespaceCasing>(), sp.GetRequiredService<IReadModelSinkProvenance>(), sp.GetRequiredService<IEventCompliance>()),
                new Cratis.Chronicle.Services.ReadModels.MaterializedReadModels(grainFactory, sp.GetRequiredService<IReadModelReadBindings>(), sp.GetRequiredService<IReadModelsCompliance>(), sp.GetRequiredService<ILogger<Cratis.Chronicle.Services.ReadModels.MaterializedReadModels>>(), sp.GetRequiredService<Cratis.Chronicle.Namespaces.INamespaceCasing>()),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.ReadModelExplorer.ReadModelExplorer>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Jobs.Jobs>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Seeding.EventSeeding>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Security.Users>(sp),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Security.Applications>(sp),
                new Cratis.Chronicle.Services.Host.Server(
                    sp.GetRequiredService<Cratis.Chronicle.DevelopmentTools.KernelStateResetter>()),
                new Cratis.Chronicle.Services.Clients.ConnectionService(
                    grainFactory,
                    sp.GetRequiredService<ILocalSiloDetails>(),
                    sp.GetRequiredService<ConnectedClientsQuery>(),
                    sp.GetRequiredService<Cratis.Chronicle.Services.Clients.OpenConnections>(),
                    sp.GetRequiredService<IConnectionOwnership>(),
                    sp.GetRequiredService<IConnectedClientsVisibility>(),
                    sp.GetRequiredService<ILogger<Cratis.Chronicle.Services.Clients.ConnectionService>>(),
                    sp.GetRequiredService<IOptions<ChronicleOptions>>(),
                    reservationVerifier: sp.GetRequiredService<IConnectionReservationVerifier>(),
                    refusals: sp.GetRequiredService<Cratis.Chronicle.Services.RefusalLogThrottle>(),
                    clusterReleases: sp.GetService<IClusterReleases>()),
                ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.EventSources.EventSources>(sp))
            {
                Imports = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Imports.Imports>(sp),
                Branches = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Branches.Branches>(sp),
                Occurrences = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Occurrences.Occurrences>(sp),
                Secrets = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Secrets.Secrets>(sp),
                EventStoreSubscriptionContributions = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Observation.EventStoreSubscriptions.EventStoreSubscriptionContributions>(sp),
                ConstraintIndexes = ActivatorUtilities.CreateInstance<Cratis.Chronicle.Services.Events.Constraints.Operator.ConstraintIndexes>(sp)
            };

            // Served by the very reactors and reducers above, so a multiplexed stream and a per-observer call behave the same.
            return services with
            {
                MultiplexedObservation = new Cratis.Chronicle.Services.Observation.Multiplexed.MultiplexedObservation(
                    services.Reactors,
                    services.Reducers,
                    sp.GetRequiredService<ILogger<Cratis.Chronicle.Services.Observation.Multiplexed.MultiplexedObservation>>())
            };
        });

        return builder;
    }

    /// <summary>
    /// Creates the reactor service used by the in-process kernel.
    /// </summary>
    /// <param name="sp">The silo's service provider.</param>
    /// <param name="grainFactory">The silo's grain factory.</param>
    /// <param name="jsonSerializerOptions">The kernel's JSON serializer options.</param>
    /// <returns>The reactor service.</returns>
    internal static Cratis.Chronicle.Services.Observation.Reactors.Reactors CreateReactors(
        IServiceProvider sp,
        IGrainFactory grainFactory,
        JsonSerializerOptions jsonSerializerOptions) => new(
            grainFactory,
            sp.GetRequiredService<IClientReactorSubscriptions>(),
            sp.GetRequiredService<IReactorMediator>(),
            sp.GetRequiredService<IStorage>(),
            jsonSerializerOptions,
            sp.GetRequiredKeyedService<Cratis.Traces.IActivitySource<Cratis.Chronicle.Services.Observation.Reactors.Reactors>>(Cratis.Chronicle.Concepts.WellKnown.MeterName),
            sp.GetRequiredService<IOptions<ChronicleOptions>>(),
            sp.GetRequiredService<IConnectionOwnership>(),
            sp.GetRequiredService<ILogger<Cratis.Chronicle.Services.Observation.Reactors.Reactors>>(),
            sp.GetRequiredService<IObserverRegistrationGate>(),
            sp.GetRequiredService<Cratis.Chronicle.Namespaces.INamespaceCasing>(),
            sp.GetRequiredService<Cratis.Chronicle.Supervision.ISiloSupervisor>(),
            sp.GetRequiredService<Cratis.Chronicle.Observation.IDormantObservers>(),
            telemetry: sp.GetService<IRegistrationTelemetry>(),
            reservationVerifier: sp.GetRequiredService<IConnectionReservationVerifier>());

    /// <summary>
    /// Creates the reducer service used by the in-process kernel.
    /// </summary>
    /// <param name="sp">The silo's service provider.</param>
    /// <param name="grainFactory">The silo's grain factory.</param>
    /// <param name="expandoObjectConverter">The converter for read model state.</param>
    /// <param name="jsonSerializerOptions">The kernel's JSON serializer options.</param>
    /// <returns>The reducer service.</returns>
    internal static Cratis.Chronicle.Services.Observation.Reducers.Reducers CreateReducers(
        IServiceProvider sp,
        IGrainFactory grainFactory,
        IExpandoObjectConverter expandoObjectConverter,
        JsonSerializerOptions jsonSerializerOptions) => new(
            grainFactory,
            sp.GetRequiredService<IClientReducerSubscriptions>(),
            sp.GetRequiredService<IReducerMediator>(),
            expandoObjectConverter,
            jsonSerializerOptions,
            sp.GetRequiredKeyedService<Cratis.Traces.IActivitySource<Cratis.Chronicle.Services.Observation.Reducers.Reducers>>(Cratis.Chronicle.Concepts.WellKnown.MeterName),
            sp.GetRequiredService<IOptions<ChronicleOptions>>(),
            sp.GetRequiredService<IConnectionOwnership>(),
            sp.GetRequiredService<ILogger<Cratis.Chronicle.Services.Observation.Reducers.Reducers>>(),
            sp.GetRequiredService<IObserverRegistrationGate>(),
            sp.GetRequiredService<Cratis.Chronicle.Namespaces.INamespaceCasing>(),
            sp.GetRequiredService<Cratis.Chronicle.Supervision.ISiloSupervisor>(),
            sp.GetRequiredService<IReadModelSinkProvenance>(),
            sp.GetRequiredService<Cratis.Chronicle.Observation.IDormantObservers>(),
            telemetry: sp.GetService<IRegistrationTelemetry>(),
            reservationVerifier: sp.GetRequiredService<IConnectionReservationVerifier>());

    static void ConfigureKernelInfrastructure(ISiloBuilder builder)
    {
        builder.AddActivityPropagation();

        // Silos of two releases share the cluster during a rolling upgrade. A grain interface that gained methods
        // raises its [Version], and these strategies make Orleans route a call needing the newer version to a silo
        // that has it - deactivating an older activation instead of letting it fail to decode the call - while
        // older callers keep being served by newer activations, which still have every method they know.
        // They are the Orleans defaults, set here because rolling upgrades depend on them: see
        // Documentation/contributing/kernel/grain-interfaces.mdx.
        builder.Configure<GrainVersioningOptions>(options =>
        {
            options.DefaultCompatibilityStrategy = nameof(BackwardCompatible);
            options.DefaultVersionSelectorStrategy = nameof(AllCompatibleVersions);
        });

        // Off by default; enabling requires a whole-cluster restart because silos
        // with different directory implementations cannot share a cluster.
        builder.AddConfiguredGrainDirectory().AddIncomingGrainCallFilter<CorrelationIdIncomingCallFilter>();
        builder.AddIncomingGrainCallFilter<SerializableFailureIncomingCallFilter>();
        builder.AddOutgoingGrainCallFilter<CorrelationIdOutgoingCallFilter>();
        builder.AddIncomingGrainCallFilter<UserIdentityIncomingCallFilter>();
        builder.AddOutgoingGrainCallFilter<UserIdentityOutgoingCallFilter>();
        builder.AddOutgoingGrainCallFilter<MixedReleaseCallDiagnostics>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.Diagnostics.Load.IKernelLoad, Cratis.Chronicle.Diagnostics.Load.KernelLoad>();
        builder.AddIncomingGrainCallFilter<Cratis.Chronicle.Diagnostics.Load.GrainCallLoadIncomingFilter>();
        builder.AddOutgoingGrainCallFilter<Cratis.Chronicle.Diagnostics.Load.GrainCallLoadOutgoingFilter>();
        builder.Services.TryAddSingleton<Cratis.Execution.CorrelationIdAccessor>();
        builder.Services.TryAddSingleton<ICorrelationIdAccessor, Cratis.Chronicle.Setup.Execution.CorrelationIdAccessor>();

        builder.Services.TryAddSingleton<IEventTypes, EventTypes>();
        builder.Services.TryAddSingleton<IJobTypes, JobTypes>();
        builder.Services.TryAddSingleton<IJobStepThrottle, JobStepThrottle>();
        builder.Services.TryAddSingleton<IObserverRegistrationGate, ObserverRegistrationGate>();
        builder.Services.TryAddSingleton<ISiloDepartures, SiloDepartures>();
        AddObserverJobAdmission(builder);

        // The package's JobsManager/Job/JobStep grains and JobStepThrottle resolve Cratis.Choreography.Jobs.JobsOptions,
        // not ChronicleOptions - this host never calls AddCratisChoreography (it wires the pieces individually), so
        // nothing maps one to the other unless it happens here. MaxParallelSteps preserves the pre-rip-out cap:
        // the old JobStepThrottle capped at min(Jobs.GetEffectiveMaxParallelSteps(), Observers.MaxConcurrentPartitions);
        // the package's throttle only applies GetEffectiveMaxParallelSteps() to whatever MaxParallelSteps carries,
        // so the cap has to be folded in here to keep the effective limit unchanged.
        builder.Services.TryAddSingleton(sp =>
        {
            var chronicleOptions = sp.GetRequiredService<IOptions<ChronicleOptions>>().Value;
            return Options.Create(new OrleansJobsOptions
            {
                MaxParallelSteps = Math.Min(chronicleOptions.Jobs.GetEffectiveMaxParallelSteps(), chronicleOptions.Observers.MaxConcurrentPartitions),
                MaxActiveStepsPerJob = chronicleOptions.Jobs.GetEffectiveMaxActiveStepsPerJob(),
                DeadJobThreshold = chronicleOptions.Jobs.DeadJobThreshold,
                CleanupCadence = chronicleOptions.Jobs.CleanupCadence,
                StepCheckpointBatchInterval = chronicleOptions.Jobs.StepCheckpointBatchInterval,
                StepCheckpointFlushInterval = chronicleOptions.Jobs.StepCheckpointFlushInterval
            });
        });
        builder.AddChroniclePatching();
        AddClusterReleaseSupport(builder.Services);
        builder.Services.TryAddSingleton<ITypeFormats, TypeFormats>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.Services.Clients.OpenConnections>();
        builder.Services.TryAddSingleton<IExpandoObjectConverter, ExpandoObjectConverter>();
        builder.Services.TryAddSingleton<Cratis.Chronicle.Memory.IMemoryBudget>(sp =>
        {
            var memory = sp.GetRequiredService<IOptions<ChronicleOptions>>().Value.Memory;
            var meter = sp.GetRequiredKeyedService<Cratis.Metrics.IMeter<Cratis.Chronicle.Memory.MemoryBudget>>(Cratis.Chronicle.Concepts.WellKnown.MeterName).ActualMeter;
            return new Cratis.Chronicle.Memory.MemoryBudget(
                Cratis.Chronicle.Memory.MemoryBudgetCapacity.OfAvailableMemory(memory.BudgetPercentOfAvailableMemory, memory.BudgetPercentUnderPressure),
                memory.MaximumWaitSeconds > 0 ? TimeSpan.FromSeconds(memory.MaximumWaitSeconds) : null,
                meter);
        });
    }

    static void AddClusterReleaseSupport(IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGrainInterfacePropertiesProvider, KernelReleaseInterfaceProperties>());
        services.TryAddSingleton<IClusterReleases, ClusterReleases>();

        // SQL membership needs the migrator before the cluster manifest can be resolved.
        services.TryAddSingleton<IPostgreSqlDateTimeColumnGate>(provider =>
            new PostgreSqlDateTimeColumnFloor(() => provider.GetRequiredService<IClusterReleases>()));
    }

    /// <summary>
    /// Adds the one job admission Chronicle registers and the observer job admission rules it asks, in order.
    /// </summary>
    /// <param name="builder"><see cref="ISiloBuilder"/> to add to.</param>
    /// <remarks>
    /// The rules are checked for a shared order when the silo starts, so a misregistered rule stops the silo rather
    /// than failing every observer job later.
    /// </remarks>
    static void AddObserverJobAdmission(ISiloBuilder builder)
    {
        builder.AddJobAdmission<ObserverJobAdmission>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IObserverJobAdmissionRule, ObserverOwnershipEpochRule>());
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, ObserverJobAdmissionRulesCheck>();
    }
}
