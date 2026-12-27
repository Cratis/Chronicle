// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents an implementation of <see cref="ISinkFactory"/>.
/// </summary>
/// <remarks>
/// Takes <see cref="IServiceProvider"/> and resolves <see cref="IDatabase"/> and
/// <see cref="IExpandoObjectConverter"/> lazily on <see cref="CreateFor(EventStoreName, EventStoreNamespaceName, ReadModelDefinition)"/> rather than
/// eagerly via the constructor. This lets the factory be instantiated even in modes
/// where MongoDB is not the active backend (e.g. SQL OOP integration tests load both
/// Storage.MongoDB and Storage.Sql assemblies, and <c language="csharp">IInstancesOf&lt;ISinkFactory&gt;</c>
/// enumerates every implementation, while the DI cleanup that strips inactive backends
/// removes MongoDB-only services such as <see cref="IExpandoObjectConverter"/>).
/// Construction no longer fails, and the inactive backend's sink type simply never
/// appears in any read model definition that the active backend would process.
/// </remarks>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/> used to resolve <see cref="IDatabase"/> and <see cref="IExpandoObjectConverter"/> on demand.</param>
/// <param name="typeFormats">The <see cref="ITypeFormats"/> for looking up actual types.</param>
public class SinkFactory(
    IServiceProvider serviceProvider,
    ITypeFormats typeFormats) : ISinkFactory
{
    static readonly Lazy<TimesOfDayAsTextProof> _fallbackTextProof = new(() => new());

    readonly Lazy<ISinkProvenanceCache> _provenance = new(() => serviceProvider.GetService<ISinkProvenanceCache>() ?? new SinkProvenanceCache());
    readonly Lazy<NamedSinkDatabases> _namedDatabases = new(() => new(
        serviceProvider.GetRequiredService<IOptions<ChronicleOptions>>().Value,
        MongoDBClientSettingsPreparation.GetTelemetry(serviceProvider)));
    readonly Lazy<IExpandoObjectConverter> _expandoObjectConverter = new(() => new ExpandoObjectConverter(typeFormats));
    readonly Lazy<IReadModelChangeStreams> _changeStreams = new(() => new ReadModelChangeStreams(serviceProvider.GetRequiredService<ILogger<ReadModelChangeStreams>>()));

    /// <inheritdoc/>
    public SinkTypeId TypeId => WellKnownSinkTypes.MongoDB;

    /// <inheritdoc/>
    public bool SupportsFlatCompositeKeys => true;

    /// <summary>
    /// Gets the format to store times of day in instead of the chosen one. Only specifications set it until the choice is public.
    /// </summary>
    internal TimeOfDayFormat? RequestedTimeOfDayFormat { get; init; }

    /// <summary>
    /// Gets the decoration of the write executor, letting a specification act between the conversion and the write.
    /// </summary>
    internal Func<ISinkWrites, ISinkWrites>? DecorateWrites { get; init; }

    /// <inheritdoc/>
    async Task ISinkFactory.EnsureCanKeepTimesOfDayAsText(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel, SinkName sink)
    {
        if (readModel.TimesOfDay != TimeOfDayFormat.Text) return;

        var options = serviceProvider.GetRequiredService<IOptions<ChronicleOptions>>().Value;
        if (options.Features.ProjectionGenerations)
        {
            throw new TimesOfDayAsTextNotSupportedWithProjectionGenerations(readModel.Identifier);
        }

        var request = $"Read model '{readModel.Identifier}' keeps times of day as text.";
        if (options.Storage.SchemaMode == SchemaMode.Verify)
        {
            throw new TimesOfDayAsTextRefused($"{request} The server check needs a temporary collection, and storage.schemaMode is Verify, which creates nothing.");
        }

        var database = sink.IsDefault
            ? serviceProvider.GetRequiredService<IDatabase>().GetReadModelDatabase(eventStore, @namespace)
            : _namedDatabases.Value.GetReadModelDatabase(sink, eventStore, @namespace);
        var proof = serviceProvider.GetService<TimesOfDayAsTextProof>() ?? _fallbackTextProof.Value;
        try
        {
            await proof.Ensure(database);
        }
        catch (TimesOfDayAsTextRefused exception)
        {
            throw new TimesOfDayAsTextRefused($"{request} {exception.Message}");
        }
    }

    /// <inheritdoc/>
    public ISink CreateFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel) =>
        Create(eventStore, @namespace, readModel, serviceProvider.GetRequiredService<IDatabase>().GetReadModelDatabase(eventStore, @namespace), SinkName.Default);

    /// <inheritdoc/>
    public ISink CreateFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel, SinkName sink) =>
        sink.IsDefault
            ? CreateFor(eventStore, @namespace, readModel)
            : Create(eventStore, @namespace, readModel, _namedDatabases.Value.GetReadModelDatabase(sink, eventStore, @namespace), sink);

    /// <inheritdoc/>
    public ISinkProvenanceStorage GetProvenance(EventStoreName eventStore, EventStoreNamespaceName @namespace, SinkName sink, ReadModelContainerName? containerName = null)
    {
        var database = sink.IsDefault
            ? serviceProvider.GetRequiredService<IDatabase>().GetReadModelDatabase(eventStore, @namespace)
            : _namedDatabases.Value.GetReadModelDatabase(sink, eventStore, @namespace);
        return BindProvenance(eventStore, @namespace, sink, database);
    }

    static TimeOfDayFormat ChooseTimeOfDayFormat() => TimeOfDayFormat.Date;

    ISinkProvenanceStorage BindProvenance(EventStoreName eventStore, EventStoreNamespaceName @namespace, SinkName sink, IMongoDatabase database)
    {
        object route = (typeof(SinkFactory), eventStore, @namespace, sink);
        if (database is ReleasableMongoDatabase handle)
        {
            handle.Release.ThrowIfReleased();
            route = new SinkProvenanceRoute(route, handle.Release.HasStarted, handle.Release.Lifetime);
        }
        return _provenance.Value.Bind(route, () => new SinkProvenanceStorage(database));
    }

    Sink Create(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel, IMongoDatabase readModelDatabase, SinkName sink)
    {
        // A named sink stores to MongoDB whatever engine the kernel runs on, and the kernel removes the MongoDB storage services
        // when it runs on another one, so the collaborators a MongoDB sink needs fall back to instances of its own.
        var requestedFormat = RequestedTimeOfDayFormat ?? ChooseTimeOfDayFormat();
#pragma warning disable CA2000 // Held by the sink for as long as it lives.
        ISinkWrites? fencedWrites = CreateFencedWrites(eventStore, @namespace, readModel, readModelDatabase);
#pragma warning restore CA2000
        SinkCollections mongoDBSinkCollections = null!;

        ISinkWrites WritesFor(TimeOfDayFormat format)
        {
            if (fencedWrites is not null && format == TimeOfDayFormat.Text)
            {
                throw new TimesOfDayAsTextNotSupportedWithProjectionGenerations(readModel.Identifier);
            }

            ISinkWrites unfenced = format == TimeOfDayFormat.Text ? new TextTimeSinkWrites() : UnfencedSinkWrites.Instance;
            var writes = fencedWrites ?? new RefusalObservingSinkWrites(unfenced, _ => mongoDBSinkCollections.ForgetFormat());
            return DecorateWrites?.Invoke(writes) ?? writes;
        }

        var requestedWrites = WritesFor(requestedFormat);
        mongoDBSinkCollections = new SinkCollections(
            readModel,
            readModelDatabase,
            serviceProvider.GetRequiredService<ILogger<SinkCollections>>(),
            requestedWrites,
            new MongoDBGenerationContainerClaims(readModelDatabase),
            BindProvenance(eventStore, @namespace, sink, readModelDatabase),
            new RegisteredReadModels(serviceProvider, eventStore))
        {
            RequestedFormat = requestedFormat
        };

        SinkTimeMode CreateMode(TimeOfDayFormat format, ISinkWrites writes)
        {
            // The shared converter writes dates, so a read model stored as text gets one of its own.
            var expandoObjectConverter = format == TimeOfDayFormat.Text
                ? new ExpandoObjectConverter(typeFormats, format)
                : serviceProvider.GetService<IExpandoObjectConverter>() ?? _expandoObjectConverter.Value;
            var mongoDBConverter = new MongoDBConverter(
                expandoObjectConverter,
                typeFormats,
                readModel,
                serviceProvider.GetRequiredService<ILogger<MongoDBConverter>>(),
                format);
            var changesetConverter = new ChangesetConverter(
                readModel,
                mongoDBConverter,
                mongoDBSinkCollections,
                expandoObjectConverter,
                serviceProvider.GetRequiredService<ILogger<ChangesetConverter>>(),
                writes);
            return new SinkTimeMode(mongoDBConverter, expandoObjectConverter, changesetConverter, writes);
        }

        var requested = CreateMode(requestedFormat, requestedWrites);
        var otherFormat = requestedFormat == TimeOfDayFormat.Text ? TimeOfDayFormat.Date : TimeOfDayFormat.Text;

        return new Sink(
            readModel,
            requested.Converter,
            mongoDBSinkCollections,
            requested.ChangesetConverter,
            requested.ExpandoObjectConverter,
            serviceProvider.GetService<IReadModelChangeStreams>() ?? _changeStreams.Value,
            serviceProvider.GetRequiredService<ILogger<Sink>>(),
            requested.Writes,
            serviceProvider.GetRequiredService<IStorageAuthorizationDiagnostics>())
        {
            BulkCacheMetrics = BulkStateCacheMetrics.For(serviceProvider.GetKeyedService<IMeter<BulkStateCacheMetrics>>(WellKnown.MeterName)?.ActualMeter),
            TimeModes = new(requested, () => CreateMode(otherFormat, WritesFor(otherFormat)), mongoDBSinkCollections)
            {
                CanUseOther = fencedWrites is null || otherFormat != TimeOfDayFormat.Text
            }
        };
    }

    FencedSinkWrites? CreateFencedWrites(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel, IMongoDatabase readModelDatabase)
    {
        if (serviceProvider.GetService<IOptions<ChronicleOptions>>()?.Value.Features.ProjectionGenerations != true)
        {
            return null;
        }

        Task.Run(() => MongoTopology.RequireTransactions(readModelDatabase)).GetAwaiter().GetResult();
        var tokens = new ClaimingFenceTokenSource(new FenceGates(readModelDatabase), $"{eventStore}/{@namespace}/{readModel.Identifier}", readModel.LatestGeneration.Value);
        return new FencedSinkWrites(
            tokens,
            new FencedBatchExecutor(new MongoFenceStore(readModelDatabase)),
            serviceProvider.GetRequiredService<IOptions<ChronicleOptions>>().Value.ReadModels.MaxBatchSize);
    }
}
