// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Generations;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Graphs;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Projections.Generations;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.DependencyInjection;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Represents an implementation of <see cref="IProjectionPipelineManager"/>.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for working with storage.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="objectComparer"><see cref="IObjectComparer"/> for comparing objects.</param>
/// <param name="typeFormats"><see cref="ITypeFormats"/> for resolving actual CLR types for schemas.</param>
/// <param name="readModelsCompliance">The <see cref="IReadModelsCompliance"/> for encrypting and decrypting compliance and security fields.</param>
/// <param name="options">The <see cref="ChronicleOptions"/> holding the read model write configuration.</param>
/// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
/// <param name="provenance">The database provenance coordinator.</param>
/// <param name="meter">The pipeline manager meter.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/> used to schedule sweeps and judge idleness.</param>
/// <param name="watchGates">The <see cref="IProjectionWatchGates"/> telling whether a projection is watched; without it no projection is considered watched.</param>
/// <param name="futuresMetrics">The futures metrics recorder.</param>
/// <param name="clusterReleases">The releases of the silos in the cluster.</param>
[Singleton]
public partial class ProjectionPipelineManager(
    IStorage storage,
    IGrainFactory grainFactory,
    IObjectComparer objectComparer,
    ITypeFormats typeFormats,
    IReadModelsCompliance readModelsCompliance,
    IOptions<ChronicleOptions> options,
    ILoggerFactory loggerFactory,
    IReadModelSinkProvenance provenance,
    [FromKeyedServices(WellKnown.MeterName)] IMeter<ProjectionPipelineManager>? meter = null,
    TimeProvider? timeProvider = null,
    IProjectionWatchGates? watchGates = null,
    ProjectionFuturesMetrics? futuresMetrics = null,
    IClusterReleases? clusterReleases = null) : IProjectionPipelineManager, ILifecycleParticipant<ISiloLifecycle>
{
    /// <summary>How often, at most, idle pipelines are looked for.</summary>
    internal static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(5);

    /// <summary>How long a pipeline must show no activity before it is released.</summary>
    internal static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Owns pipelines with buffered work, independently of the compiled-graph LRU.
    /// Entries are released by explicit eviction/clear, or by the idle sweep once a pipeline has shown no activity
    /// (see <see cref="IProjectionPipeline.GetActivity"/>) for <see cref="IdleTimeout"/>.
    /// </summary>
    readonly ConcurrentDictionary<string, ProjectionPipelineBinding> _pipelines = new();

    /// <summary>
    /// Owns evicted pipelines that still hold an open bulk or replay session, so the session stays discoverable until it drains.
    /// </summary>
    readonly ConcurrentDictionary<string, ProjectionPipelineBinding> _draining = new();
    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    readonly ProjectionPipelineManagerMetrics _metrics = new(meter, options.Value.Telemetry.MetricNames);

    /// <summary>
    /// The registrations already warned about, so an ineligible global projection is reported once per silo and not once per namespace.
    /// </summary>
    readonly ConcurrentDictionary<string, byte> _warnedGlobalProjections = new();

    /// <summary>Take before sampling binding idleness. Never acquire a pipeline handle lock under this gate.</summary>
    readonly object _registryGate = new();

    /// <summary>
    /// Per-projection handle lock keyed by (eventStore, namespace, projectionId).
    /// </summary>
    /// <remarks>
    /// Survives pipeline cache eviction (which happens on every Replay) so concurrent Handle
    /// calls across an old pipeline (still held by an already-activated subscriber) and a
    /// new pipeline (the one EvictFor just created for the replay) still serialize on the
    /// same lock. Without this, the read-modify-write cycle in SetInitialState → HandleEvent
    /// → SaveChanges races for hierarchical or join projections, leaving parent/child links
    /// empty. Each lock stripes purely event-source-keyed projections per event source id and
    /// serializes all other projections coarsely. The registry holds locks weakly: a lock lives as long as a pipeline references it,
    /// so old and new pipelines of one projection share it while locks of unused projections are released.
    /// </remarks>
    readonly ProjectionHandleLocks _handleLocks = new();

    /// <summary>Tracks revisions kept alive by in-flight acquisitions and live pipelines, not by retired keys.</summary>
    readonly Dictionary<string, WeakReference<Publication>> _publications = [];
    long _clearRevision;

    /// <summary>Gets the number of pipelines currently retained.</summary>
    internal int PipelineCount => _pipelines.Count;

    /// <summary>Gets the number of evicted pipelines still draining an open session.</summary>
    internal int DrainingCount => _draining.Count;

    /// <summary>Gets the number of handle lock keys currently registered.</summary>
    internal int HandleLockCount => _handleLocks.Count;

    /// <inheritdoc/>
    public bool TryGetFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionId id, [NotNullWhen(true)] out ProjectionPipelineBinding? binding)
    {
        var key = KeyHelper.Combine(eventStore, @namespace, id);
        lock (_registryGate)
        {
            // A pipeline still owning an open session is preferred: its flush and end must reach the session.
            if (_draining.TryGetValue(key, out var draining))
            {
                if (draining.Pipeline.IsPinned())
                {
                    binding = draining;
                    return true;
                }

                _draining.TryRemove(key, out _);
            }

            return _pipelines.TryGetValue(key, out binding);
        }
    }

    /// <inheritdoc/>
    public bool TryGetCurrent(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionId id, [NotNullWhen(true)] out ProjectionPipelineBinding? binding) =>
        _pipelines.TryGetValue(KeyHelper.Combine(eventStore, @namespace, id), out binding);

    /// <inheritdoc/>
    public async Task<IProjectionPipeline> GetFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, EngineProjection projection) =>
        (await GetBindingFor(eventStore, @namespace, projection)).Pipeline;

    /// <inheritdoc/>
    public async Task<ProjectionPipelineBinding> GetBindingFor(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EngineProjection projection,
        Func<bool>? isCurrent = null)
    {
        var key = KeyHelper.Combine(eventStore, @namespace, projection.Identifier);
        var observation = ObservePublication(key);

        // Graph payload stays in the observing namespace, even for a Global projection.
        var sinkNamespace = projection.Graph is null && projection.Scope == ProjectionScope.Global ? EventStoreNamespaceName.NotSet : @namespace;
        await EnsureProvenance(eventStore, sinkNamespace, projection);
        if (ExistingBinding(key, observation, projection, isCurrent) is { } existing) return existing;

        var namespaceStorage = storage.GetEventStore(eventStore).GetNamespace(@namespace);

        if (projection.Graph is { } graph)
        {
            var graphSink = await namespaceStorage.Sinks.GetGraphFor(projection.ReadModel);
            var graphPipeline = new GraphProjectionPipeline(
                projection,
                new GraphChangesetBuilder(graph, graphSink, projection.Identifier),
                graphSink,
                _handleLocks.GetFor(key),
                objectComparer,
                loggerFactory.CreateLogger<GraphProjectionPipeline>())
            {
                VerifyProvenance = () => EnsureProvenance(eventStore, sinkNamespace, projection)
            };
            return Publish(key, observation, projection, graphPipeline, isCurrent);
        }

        // A projection is observed per namespace whatever its scope - the events it reacts to only exist there.
        // The scope decides where the result lands. A globally scoped projection resolves its sink against the
        // NotSet namespace, the same event-store-level sentinel event seeding uses, so every namespace's observer
        // accumulates into a single instance. Everything else stays namespaced, which is the default and the
        // behavior every existing projection already has.
        var sinkStorage = projection.Scope == ProjectionScope.Global
            ? storage.GetEventStore(eventStore).GetNamespace(EventStoreNamespaceName.NotSet)
            : namespaceStorage;

        // Sinks owns the sink cache and its replay/bulk mode. Replacing a pipeline must reuse
        // that sink rather than begin replay again (which would clear already replayed data).
        var sink = await sinkStorage.Sinks.GetFor(projection.ReadModel);
        if (projection.FencedGlobalIneligibilityReason is { } reason && _warnedGlobalProjections.TryAdd($"{eventStore}/{projection.Identifier}/{projection.DefinitionFingerprint}", 0))
        {
            loggerFactory.CreateLogger<ProjectionPipeline>().GlobalProjectionWrittenWithoutRevisionChecks(projection.Identifier.ToString(), reason);
        }

        var projectionFutures = grainFactory.GetProjectionFutures(eventStore, @namespace, projection.Identifier);
        var newPipeline = Build(eventStore, @namespace, sinkNamespace, projection, namespaceStorage, namespaceStorage.Changesets, sink, new ProjectionFuturesStore(projectionFutures), key, null);
        return Publish(key, observation, projection, newPipeline, isCurrent);
    }

    /// <inheritdoc/>
    public async Task<IProjectionPipeline> GetFor(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EngineProjection projection,
        MaterializationGenerationIdentity generation)
    {
        if (projection.Graph is not null) throw new EventGenerationDeliveryNotSupported();
        MaterializationGenerationCapabilities.ThrowIfCannotBuild(projection, generation);
        var key = GenerationKey(eventStore, @namespace, generation);
        var observation = ObservePublication(key);
        await EnsureProvenance(eventStore, @namespace, projection);
        if (ExistingBinding(key, observation, projection, null) is { } existing) return existing.Pipeline;

        var namespaceStorage = storage.GetEventStore(eventStore).GetNamespace(@namespace);

        // The generation addresses its destination explicitly; it never goes through the read model's own container
        // or its sink's replay mode, so two generations of one read model never share a sink, a mode or a cache entry.
        var sink = await namespaceStorage.Sinks.GetFor(projection.ReadModel, generation.Destination);

        // Futures, like observer state, belong to the generation's observer. Generation 1's observer is the projection
        // itself, so its futures stay where they always were.
        var projectionFutures = grainFactory.GetProjectionFutures(eventStore, @namespace, generation.ObserverId);
        var newPipeline = Build(eventStore, @namespace, @namespace, projection, namespaceStorage, namespaceStorage.Changesets, sink, new ProjectionFuturesStore(projectionFutures), key, generation);
        return Publish(key, observation, projection, newPipeline, null).Pipeline;
    }

    /// <inheritdoc/>
    public IProjectionPipeline CreateIsolated(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EngineProjection projection,
        ISink sink)
    {
        var namespaceStorage = storage.GetEventStore(eventStore).GetNamespace(@namespace);

        // Never cached and never keyed like the live pipeline, so the live pipeline, its handle lock and its cache entry stay as they are.
        // The pipeline holds its own lock, so the key is released again rather than accumulating one entry per rebuild.
        var isolatedKey = $"{KeyHelper.Combine(eventStore, @namespace, projection.Identifier)}/isolated/{Guid.NewGuid():N}";
        var pipeline = Build(eventStore, @namespace, @namespace, projection, namespaceStorage, new PartitionRebuildChangesets(), sink, new PartitionRebuildFutures(), isolatedKey, null);
        _handleLocks.Remove(isolatedKey);
        return pipeline;
    }

    /// <inheritdoc/>
    public void EvictFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ProjectionId id)
    {
        Retire(KeyHelper.Combine(eventStore, @namespace, id));
        _metrics.Pipelines(_pipelines.Count);
    }

    /// <inheritdoc/>
    public void EvictFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, MaterializationGenerationIdentity generation) =>
        Evict(GenerationKey(eventStore, @namespace, generation));

    /// <inheritdoc/>
    public void Clear()
    {
        lock (_registryGate)
        {
            _clearRevision++;
            _pipelines.Clear();
            _draining.Clear();
            _publications.Clear();
        }

        _metrics.Pipelines(0);
    }

    /// <summary>Releases the pipelines that have shown no activity for <see cref="IdleTimeout"/>.</summary>
    internal void SweepIdle()
    {
        var now = _time.GetUtcNow();
        ICollection<KeyValuePair<string, ProjectionPipelineBinding>> entries = _pipelines;
        lock (_registryGate)
        {
            foreach (var entry in _pipelines.ToArray())
            {
                if (entry.Value.Pipeline.IsPinned() || !entry.Value.IsIdle(now, IdleTimeout)) continue;
                if (!entries.Remove(entry)) continue;
                entry.Value.Swept = true;
                entry.Value.Pipeline.ClearPreparedPage();
            }

            foreach (var entry in _publications.Where(entry => !entry.Value.TryGetTarget(out _)).ToArray())
            {
                _publications.Remove(entry.Key);
            }

            foreach (var entry in _draining.ToArray())
            {
                if (!entry.Value.Pipeline.IsPinned()) _draining.TryRemove(entry.Key, out _);
            }
        }

        _handleLocks.Prune();
        _metrics.Pipelines(_pipelines.Count);
    }

    /// <summary>
    /// Gets the cache and handle lock key of a generation.
    /// </summary>
    /// <remarks>
    /// Generation 1 writes the projection's own container, so it shares the key - and with it the pipeline and the handle
    /// lock - with the projection. Every later generation is keyed by projection and generation explicitly, never by its
    /// observer identifier, so it cannot collide with a projection that happens to carry that identifier.
    /// </remarks>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="generation">The <see cref="MaterializationGenerationIdentity"/>.</param>
    /// <returns>The key.</returns>
    static string GenerationKey(EventStoreName eventStore, EventStoreNamespaceName @namespace, MaterializationGenerationIdentity generation) =>
        generation.Generation.IsFirst
            ? KeyHelper.Combine(eventStore, @namespace, generation.ProjectionId)
            : KeyHelper.Combine(eventStore, @namespace, generation.ProjectionId, generation.Generation);

    void Evict(string key)
    {
        Retire(key)?.Pipeline.ClearPreparedPage();
        _metrics.Pipelines(_pipelines.Count);
    }

    /// <summary>
    /// Removes a binding from the current pipelines. A pipeline still holding an open bulk or replay session is kept
    /// discoverable as draining, because its flush and end must still reach the pipeline that owns the session.
    /// </summary>
    /// <param name="key">The binding key.</param>
    /// <returns>The removed binding, if there was one.</returns>
    ProjectionPipelineBinding? Retire(string key)
    {
        lock (_registryGate)
        {
            if (_publications.TryGetValue(key, out var weak) && weak.TryGetTarget(out var publication)) publication.Revision++;
            if (!_pipelines.TryRemove(key, out var binding)) return null;
            KeepWhileDraining(key, binding);
            return binding;
        }
    }

    void KeepWhileDraining(string key, ProjectionPipelineBinding binding)
    {
        if (!binding.Pipeline.IsPinned()) return;
        if (_draining.TryGetValue(key, out var existing) && existing.Pipeline.IsPinned()) return;
        _draining[key] = binding;
    }

    BuildObservation ObservePublication(string key)
    {
        lock (_registryGate)
        {
            if (!_publications.TryGetValue(key, out var weak) || !weak.TryGetTarget(out var publication))
            {
                publication = new();
                _publications[key] = new(publication);
            }

            return new(publication, publication.Revision, _clearRevision);
        }
    }

    /// <summary>Checks a cache hit under the same eviction and replacement rules used for publication.</summary>
    ProjectionPipelineBinding? ExistingBinding(string key, BuildObservation observation, EngineProjection projection, Func<bool>? isCurrent)
    {
        lock (_registryGate) return CheckPublication(key, observation, projection, isCurrent);
    }

    ProjectionPipelineBinding? CheckPublication(string key, BuildObservation observation, EngineProjection projection, Func<bool>? isCurrent, bool publishing = false)
    {
        if (isCurrent?.Invoke() == false) throw new ProjectionPipelineAcquisitionSuperseded();
        var superseded = observation.ClearRevision != _clearRevision || observation.Revision != observation.Publication.Revision;
        // After a cache miss, a binding at the same revision is a swept session owner that reattached, not a new publication.
        if ((!publishing || superseded) && _pipelines.TryGetValue(key, out var current) && current.IsFor(projection)) return current;
        if (superseded)
        {
            throw new ProjectionPipelineAcquisitionSuperseded();
        }

        return null;
    }

    ProjectionPipelineBinding Publish(string key, BuildObservation observation, EngineProjection projection, IProjectionPipeline pipeline, Func<bool>? isCurrent)
    {
        lock (_registryGate)
        {
            if (CheckPublication(key, observation, projection, isCurrent, publishing: true) is { } winner) return winner;
            if (_pipelines.TryGetValue(key, out var previous))
            {
                previous.Pipeline.ClearPreparedPage();
                KeepWhileDraining(key, previous);
            }

            var published = observation with { Revision = ++observation.Publication.Revision };
            var binding = new ProjectionPipelineBinding(projection, pipeline)
            {
                WasInvalidated = () => WasInvalidated(published)
            };
            pipeline.ObserveSessions(() => Rebind(key, binding, published));
            _pipelines[key] = binding;
            _metrics.Pipelines(_pipelines.Count);
            return binding;
        }
    }

    bool WasInvalidated(BuildObservation published)
    {
        lock (_registryGate) return published.ClearRevision != _clearRevision || published.Revision != published.Publication.Revision;
    }

    void Rebind(string key, ProjectionPipelineBinding binding, BuildObservation published)
    {
        lock (_registryGate)
        {
            // A hard reset discarded the route entirely; eviction only prevents it becoming current again.
            if (published.ClearRevision != _clearRevision) return;
            if (published.Revision != published.Publication.Revision)
            {
                KeepWhileDraining(key, binding);
            }
            else if (binding.Swept && _pipelines.TryAdd(key, binding))
            {
                binding.Swept = false;
            }
        }

        _metrics.Pipelines(_pipelines.Count);
    }

    ProjectionPipeline Build(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventStoreNamespaceName sinkNamespace,
        EngineProjection projection,
        IEventStoreNamespaceStorage namespaceStorage,
        IChangesetStorage changesetStorage,
        ISink sink,
        IProjectionFuturesStore projectionFutures,
        string key,
        MaterializationGenerationIdentity? generation)
    {
        var replayScopedStorage = new ReplayScopedEventSequenceStorage(namespaceStorage.GetEventSequence(projection.EventSequenceId));
        var futuresTracker = new ProjectionFuturesTracker(_time);
        var encryptChangeset = new EncryptChangeset(readModelsCompliance, objectComparer, eventStore, @namespace);
        var decryptInitialState = new DecryptInitialState(readModelsCompliance, eventStore, @namespace);

        // Match the persisted grain's identity, and do not overwrite its readings with an isolated rebuild's futures.
        var futuresKey = projectionFutures is ProjectionFuturesStore
            ? new ProjectionFuturesKey(generation?.ObserverId.Value ?? projection.Identifier.Value, eventStore, @namespace)
            : null;
        var resolveFuturesStep = new ResolveFutures(futuresTracker, projectionFutures, typeFormats, objectComparer, encryptChangeset, loggerFactory.CreateLogger<ResolveFutures>(), replayScopedStorage, sink, futuresMetrics, futuresKey)
        {
            ClusterReleases = futuresKey is null ? null : clusterReleases,
            Parking = futuresKey is null ? null : options.Value.ReadModels.Futures
        };

        IEnumerable<ICanPerformProjectionPipelineStep> steps =
        [
            new ResolveKey(replayScopedStorage, sink, typeFormats, loggerFactory.CreateLogger<ResolveKey>()),
            new SetInitialState(sink, loggerFactory.CreateLogger<SetInitialState>()),
            decryptInitialState,
            new HandleEvent(replayScopedStorage, sink, loggerFactory.CreateLogger<HandleEvent>()),
            new VerifyFlatCompositeKey(),
            encryptChangeset,
            new StoreFutures(futuresTracker, projectionFutures, loggerFactory.CreateLogger<StoreFutures>())
            {
                ClusterReleases = futuresKey is null ? null : clusterReleases,
                Parking = futuresKey is null ? null : options.Value.ReadModels.Futures
            },
            resolveFuturesStep,
            new SaveChanges(projectionFutures, sink, changesetStorage, options.Value.ReadModels.GuardSinkWritesOnWatermark, loggerFactory.CreateLogger<SaveChanges>(), generation?.Destination)
            {
                ChildJoinProtection = (objectComparer, decryptInitialState, encryptChangeset),
                WatchGate = watchGates?.GateFor(new ProjectionChangesetNotifierKey(projection.Identifier.Value, eventStore, @namespace)) ?? ProjectionWatchGate.Closed,
                AnyoneWatching = watchGates is null ? null : () => grainFactory.GetGrain<IProjectionChangesetNotifier>(new ProjectionChangesetNotifierKey(projection.Identifier.Value, eventStore, @namespace)).HasSubscribers()
            }
        ];

        var handleLock = _handleLocks.GetFor(key);

        return new ProjectionPipeline(
            projection,
            sink,
            changesetStorage,
            objectComparer,
            steps,
            handleLock,
            replayScopedStorage,
            loggerFactory.CreateLogger<ProjectionPipeline>(),
            () => EnsureProvenance(eventStore, sinkNamespace, projection),
            generation,

            // The sink of a globally scoped projection is shared by every namespace's pipeline: no window of its own.
            // A generation writes to its own destination, so it keeps its window.
            generation is not null || projection.Scope != ProjectionScope.Global);
    }

    readonly record struct BuildObservation(Publication Publication, long Revision, long ClearRevision);

    sealed class Publication
    {
        internal long Revision { get; set; }
    }
}
