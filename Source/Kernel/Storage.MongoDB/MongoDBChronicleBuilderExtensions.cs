// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.MongoDB;
using Cratis.Choreography.Storage.MongoDB.Jobs;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Observation;
using Cratis.Chronicle.Storage.MongoDB.Schema;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.SingleWriter;
using Cratis.Compliance.MongoDB;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Orleans.Providers.MongoDB.Configuration;
using Orleans.Providers.MongoDB.Utils;

namespace Cratis.Chronicle.Setup;

/// <summary>
/// Extension methods for <see cref="IChronicleBuilder"/> for configuring Chronicle to use MongoDB.
/// </summary>
public static class MongoDBChronicleBuilderExtensions
{
    /// <summary>
    /// Configure Chronicle to use MongoDB, based on the <see cref="ChronicleOptions"/>.
    /// </summary>
    /// <param name="builder"><see cref="IChronicleBuilder"/> to configure.</param>
    /// <param name="options"><see cref="ChronicleOptions"/> to use.</param>
    /// <returns><see cref="IChronicleBuilder"/> for continuation.</returns>
    /// <remarks>
    /// <see cref="Configuration.Storage.ConnectionResolution"/> resolves where the cluster, event store, namespace and
    /// read model databases are. Orleans membership, reminders and the jobs storage keep using the configured server.
    /// </remarks>
    public static IChronicleBuilder WithMongoDB(this IChronicleBuilder builder, ChronicleOptions options)
    {
        builder.WithMongoDB(options.Storage.ConnectionDetails, WellKnownDatabaseNames.Chronicle, options.Clustering.Type == ClusteringType.MongoDB, options.Storage.DatabaseNamePrefix, options.Storage.SystemDatabaseName);
        builder.ConfigureServices(services =>
        {
            services.AddStorageConnectionResolution(WellKnownConnectionStorage.MongoDB, options.Storage.ConnectionResolution);
            services.AddSingleton<MongoDBIndexProvisioner>();
            services.AddSingleton<IMongoDBIndexProvisioner>(provider => provider.GetRequiredService<MongoDBIndexProvisioner>());
            services.AddSingleton<IMongoDBCapabilityProbe, MongoDBCapabilityProbe>();
        });
        builder.SiloBuilder.AddStartupTask<VerifyMongoDBCapabilities>(ServiceLifecycleStage.First);
        builder.SiloBuilder.AddStartupTask<VerifyMongoDBIndexes>(ServiceLifecycleStage.First);
        return builder;
    }

    /// <summary>
    /// Configure Chronicle to use MongoDB.
    /// </summary>
    /// <param name="builder"><see cref="IChronicleBuilder"/> to configure.</param>
    /// <param name="server">Connection string for the MongoDB server.</param>
    /// <param name="database">Name of the database to use. Defaults to the <see cref="WellKnownDatabaseNames.Chronicle"/>.</param>
    /// <param name="useClustering">Whether to also use MongoDB for Orleans cluster membership, letting multiple nodes form one cluster.</param>
    /// <param name="databaseNamePrefix">The prefix prepended to every database name. Empty preserves the default names.</param>
    /// <param name="systemDatabaseName">The name the System event store's databases are named by, in place of the event store name.</param>
    /// <returns><see cref="IChronicleBuilder"/> for continuation.</returns>
    public static IChronicleBuilder WithMongoDB(this IChronicleBuilder builder, string server, string database = WellKnownDatabaseNames.Chronicle, bool useClustering = false, string databaseNamePrefix = "", string systemDatabaseName = Configuration.Storage.DefaultSystemDatabaseName)
    {
        var settings = GetMongoClientSettings(server);
        database = Storage.MongoDB.DatabaseNames.WithPrefix(database, databaseNamePrefix);

        builder.ConfigureServices(services =>
        {
            services.Configure<MongoDBStorageOptions>(options =>
            {
                options.DatabaseNamePrefix = databaseNamePrefix;
                options.SystemDatabaseName = systemDatabaseName;
            });
            services.AddSingleton(provider => new OrleansMongoDBClientSettings(MongoDBClientSettingsPreparation.Prepare(
                settings, MongoDBClientSettingsPreparation.OrleansProvider, MongoDBClientSettingsPreparation.GetTelemetry(provider))));
            var mongoClientDescriptor = services.LastOrDefault(_ => !_.IsKeyedService && _.ServiceType == typeof(IMongoClient));
            if (mongoClientDescriptor is null || mongoClientDescriptor.Lifetime != ServiceLifetime.Singleton)
            {
                // Orleans adds its default client and factory after this callback. Give it a dedicated client
                // unless an existing singleton IMongoClient is already safe for the default factory to consume.
                // This also covers Chronicle being configured before Arc adds its scoped resilience proxy.
                // Construct the Orleans factory from Chronicle's settings so it owns a singleton-safe client while
                // leaving Arc's IMongoClient registration and lifetime untouched. Never replace a consumer-provided
                // IMongoClientFactory.
                services.TryAddSingleton<IMongoClientFactory>(
                    provider => new DefaultMongoClientFactory(new MongoClient(GetOrleansSettings(provider))));
            }
        });

        builder.SiloBuilder.UseMongoDBClient(GetOrleansSettings);

        if (useClustering)
        {
            builder.SiloBuilder.UseMongoDBClustering(options =>
            {
                options.DatabaseName = database;
                options.Strategy = MongoDBMembershipStrategy.Multiple;
            });
        }

        builder.SiloBuilder.UseMongoDBReminders(options => options.DatabaseName = database);

        builder.ConfigureServices(services =>
        {
            services.AddConnectionResolution();
            services.TryAddSingleton<IStorageConnectionResolution>(sp => new StorageConnectionResolution(
                WellKnownConnectionStorage.MongoDB,
                new(),
                sp.GetRequiredService<IConnectionResolverFactory>()));
            services.AddSingleton<IMongoDBStorageConnections, MongoDBStorageConnections>();
            services.AddSingleton<ICanPerformKernelStateReset, MongoDBKernelStateResetHandler>();
            services.AddSingleton<IDatabase>(Database.Create);

            // One process-wide registry of the change streams read models are observed through, so every observer
            // of a collection shares one stream. Registered here as well as by convention, so it does not depend on
            // the host having run convention binding; convention binding leaves an already registered service alone.
            services.TryAddSingleton<IReadModelChangeStreams, ReadModelChangeStreams>();
            services.AddSingleton<IMongoDBClientManager>(MongoDBClientManager.Create);
            services.TryAddSingleton<IMongoDBTopology, MongoDBTopology>();
            services.AddSingleton<EncryptionKeyStorage>();
            services.AddSingleton<IEncryptionKeyFence>(sp => sp.GetRequiredService<EncryptionKeyStorage>());
            services.AddSingleton<IEncryptionKeyStorage>(sp =>
            {
                var keys = sp.GetRequiredService<EncryptionKeyStorage>();

                // The key cache is keyed by logical namespace and cannot distinguish a recreated data location.
                return sp.GetRequiredService<IOptions<ChronicleOptions>>().Value.Features.SeparateRecreatedNamespaceData
                    ? keys
                    : new CacheEncryptionKeyStorage(keys);
            });
            services.TryAddSingleton(sp => ObserverStateStorage.CreateFactory(sp.GetService<MetricSet>()));
            services.AddSingleton<IClusterStorage, ClusterStorage>();
            services.AddSingleton<ISingleWriterLeaseStorage, MongoDBSingleWriterLeaseStorage>();
            services.AddSingleton<ISystemStorage, SystemStorage>();
            services.AddSingleton<ISystemEventStoreRelocation, SystemEventStoreRelocation>();

            // The Cratis.Choreography job system storage: the same MongoDB client, databases named exactly where
            // the kernel has always kept its job state, resolved per event store and namespace. Registered
            // as IJobsStorage - that is the type the package's JobsManager grain and the kernel's storage
            // trees inject; a registration keyed only on the concrete type leaves IJobsStorage unresolved.
            // The names are matched to the casing a database already has on the server, as every other database is.
            services.AddSingleton<Choreography.Storage.IJobsStorage>(sp =>
            {
                // A rehearsal keeps its jobs in its own database; a branch in suffixed collections of its origin's database.
                var nativeClient = sp.GetRequiredService<IMongoDBClientManager>().GetClientFor(settings);
                var jobsClient = new BranchJobsMongoClient(nativeClient);

                // Resolve the database only when separation is on, so the default path creates no extra client.
                var database = new Lazy<IDatabase>(sp.GetRequiredService<IDatabase>);
                var separated = sp.GetRequiredService<IOptions<ChronicleOptions>>().Value.Features.SeparateRecreatedNamespaceData;
                var logger = sp.GetService<ILoggerFactory>()?.CreateLogger<MongoDBJobsStorage>();
                return new MongoDBJobsStorage(
                    jobsClient,
                    sp.GetRequiredService<IJobTypes>(),
                    sp.GetRequiredService<ICustomSerializers>(),
                    Options.Create(new MongoDBJobsStorageOptions
                    {
                        DatabaseNameResolver = (scope, @namespace) =>
                        {
                            var physical = separated ? database.Value.GetEventStoreDatabase(scope).ResolveStorageName(@namespace) : null;
                            var derived = Storage.MongoDB.DatabaseNames.ForPhysicalEventStoreNamespace(
                                scope,
                                Storage.MongoDB.DatabaseNames.PhysicalEventStoreNamespace(@namespace, physical),
                                databaseNamePrefix,
                                systemDatabaseName);
                            return jobsClient.NameFor(DatabaseNameCasing.Resolve(nativeClient, derived, logger), @namespace);
                        }
                    }));
            });
            services.AddSingleton<ICustomSerializers, CustomSerializers>();

            // Auto-registration only considers the assemblies named here, and the package names its own. The
            // kernel's serializers and serialization providers live in Cratis.Chronicle assemblies, so without
            // this they are discovered and skipped - the driver then reads those documents its own way, which
            // throws nothing and shows up only as a document read back in the wrong shape.
            services.Configure<CustomSerializersOptions>(
                _ => _.AssemblyNameFragments.Add("Cratis.Chronicle"));

            services.AddSingleton<JobStateSerializer>();
            services.AddSingleton<IStorage, Storage.Storage>();
            services.AddSingleton<IStorageErrorClassifier, MongoDBStorageErrorClassifier>();
            services.AddSingleton<IReservedEventSequenceIds, MongoDBReservedEventSequenceIds>();
            services.AddSingleton<Storage.Generations.Bindings.IMaterializationBindingStorage, Storage.MongoDB.Generations.Bindings.MongoDBMaterializationBindingStorage>();
            services.AddGenerationCatalog();
            services.AddSingleton<Storage.MongoDB.Generations.Gates.IGenerationGateWrites, Storage.MongoDB.Generations.Gates.MongoDBGenerationGateWrites>();

            services.AddSingleton(provider => new MongoDBClusterHealthCheck(provider.GetRequiredService<IMongoDBClientManager>(), settings));
            services.AddHealthChecks().AddCheck<MongoDBClusterHealthCheck>(
                name: "mongodb",
                timeout: TimeSpan.FromSeconds(3));
        });

        return builder;
    }

    /// <summary>
    /// Create <see cref="MongoClientSettings"/> from a server connection string.
    /// </summary>
    /// <param name="server">Connection string for the MongoDB server.</param>
    /// <returns><see cref="MongoClientSettings"/> for the connection string.</returns>
    internal static MongoClientSettings GetMongoClientSettings(string server)
    {
        var url = new MongoUrl(server);
        return MongoClientSettings.FromUrl(url);
    }

    static MongoClientSettings GetOrleansSettings(IServiceProvider provider) => provider.GetRequiredService<OrleansMongoDBClientSettings>().Value;

    sealed record OrleansMongoDBClientSettings(MongoClientSettings Value);
}
