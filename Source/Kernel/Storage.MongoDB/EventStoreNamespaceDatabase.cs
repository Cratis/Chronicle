// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.Observation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreNamespaceDatabase"/>.
/// </summary>
public class EventStoreNamespaceDatabase : IEventStoreNamespaceDatabase, IDisposable
{
    /// <summary>
    /// Indexes dropped as part of the index prune: the "eventSourceId" text index (no $text query exists; equality
    /// is served by the eventSourceId compounds), the single-field "eventTypeId" ({type:1}, covered by the
    /// type_sequenceNumber compound), the single-field "eventStreamType" (covered by the eventStreamType_eventStreamId
    /// compound), the "contentHashes" wildcard index (never filtered on), and the unused "subject_index".
    /// </summary>
    /// <summary>
    /// The historical event index names superseded by the desired event indexes.
    /// </summary>
    internal static readonly string[] ObsoleteEventIndexNames = ["eventSourceId", "eventTypeId", "eventStreamType", "contentHashes", "subject_index"];

    const string CorrelationIndexName = "correlationId";

    /// <summary>
    /// Legacy event indexes that repeat the leading keys of a longer index. Still created, in the background, so a rollback
    /// to a release that expects them keeps working; no read depends on them being present at first use.
    /// </summary>
    static readonly HashSet<string> _legacyEventIndexNames = new(StringComparer.Ordinal)
    {
        "eventSourceId_eventTypeId",
        "eventStreamType_eventStreamId",
        "eventSourceId_eventStreamType_eventStreamId",
        "eventSourceId_eventTypeId_eventStreamType_eventStreamId"
    };

    /// <summary>
    /// Known namespace operational state. Unknown names remain candidates so custom sequences
    /// and auxiliary collections populated by events cannot hide event history.
    /// </summary>
    static readonly HashSet<string> _nonEventCollections = new(StringComparer.Ordinal)
    {
        WellKnownCollectionNames.EventSequences,
        WellKnownCollectionNames.EventSequenceMutationHeads,
        WellKnownCollectionNames.EventSequenceMutationHistory,
        WellKnownCollectionNames.Observers,
        WellKnownCollectionNames.ObserverDefinitionChangeProgress,
        WellKnownCollectionNames.ObserverDefinitionChangeContinuations,
        WellKnownCollectionNames.ObserverDefinitionChangeRestartPlans,
        WellKnownCollectionNames.ObserverDefinitionChangeInventory,
        WellKnownCollectionNames.AlertIncidents,
        WellKnownCollectionNames.FailedPartitions,
        WellKnownCollectionNames.InFlightEvents,
        WellKnownCollectionNames.ObserverHandledCounts,
        WellKnownCollectionNames.Identities,
        WellKnownCollectionNames.EncryptionKeys,
        WellKnownCollectionNames.EncryptionKeyErasures,
        WellKnownCollectionNames.Jobs,
        WellKnownCollectionNames.JobSteps,
        WellKnownCollectionNames.FailedJobSteps,
        WellKnownCollectionNames.JobStepPlans,
        WellKnownCollectionNames.Recommendations,
        WellKnownCollectionNames.BehaviorPatterns,
        WellKnownCollectionNames.Branches,
        WellKnownCollectionNames.BranchTombstones,
        WellKnownCollectionNames.ReplayContexts,
        WellKnownCollectionNames.ReplayedReadModels,
        WellKnownCollectionNames.EventSeeds,
        WellKnownCollectionNames.Imports,
        WellKnownCollectionNames.ImportChunks,
        WellKnownCollectionNames.ProjectionFutures,
        WellKnownCollectionNames.Occurrences,
        WellKnownCollectionNames.OccurrenceClaimFences,
        WellKnownCollectionNames.TriggerDefinitions,
        WellKnownCollectionNames.LifecycleFanOutIntents,
        WellKnownCollectionNames.ScheduleDefinitions,
        WellKnownCollectionNames.ScheduleCursors,
        WellKnownCollectionNames.SkippedRanges,
        WellKnownCollectionNames.EffectReceipts
    };

    readonly IMongoDatabase _handle;
    readonly IMongoDatabase _database;
    readonly BranchSuffix _suffix;
    readonly IMongoDBStorageConnections? _connections;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "The client wrapper shares the database release state and does not own the client.")]
    readonly IMongoClient _client;
    readonly MongoDatabaseRelease? _standaloneClientRelease;
    readonly string _requestedDatabaseName;
    readonly ConcurrentDictionary<EventSequenceId, bool> _indexedEventSequences = [];
    readonly ConcurrentDictionary<EventSequenceId, Task> _correlationIndexBuilds = [];
    int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreNamespaceDatabase"/> class.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the database is for.</param>
    /// <param name="namespace"><see cref="EventStoreNamespaceName"/> the database is for.</param>
    /// <param name="clientManager"><see cref="IMongoDBClientFactory"/> for creating clients.</param>
    /// <param name="mongoDBOptions"><see cref="Configuration.Storage"/> configuration.</param>
    /// <param name="storageOptions">Chronicle-specific database naming options.</param>
    /// <param name="connections">Optional <see cref="IMongoDBStorageConnections"/> that resolves where each database is.</param>
    public EventStoreNamespaceDatabase(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IMongoDBClientManager clientManager,
        IOptions<MongoDBOptions> mongoDBOptions,
        IOptions<MongoDBStorageOptions>? storageOptions = null,
        IMongoDBStorageConnections? connections = null)
        : this(eventStore, @namespace, clientManager, mongoDBOptions, storageOptions, connections, null)
    {
    }

    /// <summary>Opens the physical location while retaining the logical namespace for routing and collection suffixes.</summary>
    /// <param name="eventStore">The logical event store.</param>
    /// <param name="namespace">The logical namespace or scope.</param>
    /// <param name="clientManager">The Mongo client manager.</param>
    /// <param name="mongoDBOptions">The configured default server.</param>
    /// <param name="storageOptions">The database naming options.</param>
    /// <param name="connections">The optional routed connections.</param>
    /// <param name="physicalScope">The physical scope, or null for legacy addressing.</param>
    internal EventStoreNamespaceDatabase(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IMongoDBClientManager clientManager,
        IOptions<MongoDBOptions> mongoDBOptions,
        IOptions<MongoDBStorageOptions>? storageOptions,
        IMongoDBStorageConnections? connections,
        string? physicalScope)
    {
        // A rehearsal has a database of its own; a branch keeps suffixed collections in its origin's database.
        var storageNamespace = BranchScope.EventStoreNamespaceOf(@namespace);
        _suffix = BranchScope.EventStoreSuffixOf(@namespace);
        var databaseName = DatabaseNames.ForPhysicalEventStoreNamespace(eventStore, DatabaseNames.PhysicalEventStoreNamespace(@namespace, physicalScope), storageOptions?.Value.DatabaseNamePrefix ?? string.Empty, storageOptions?.Value.SystemDatabaseName ?? Configuration.Storage.DefaultSystemDatabaseName);
        _requestedDatabaseName = databaseName;
        if (connections is not null)
        {
            _connections = connections;

            // Separated scope databases use the base route whose inventory was verified at reservation.
            _handle = physicalScope is not null && connections is MongoDBStorageConnections routed
                ? routed.GetDatabase(StorageConnectionKind.Namespace, databaseName, eventStore.Value, BranchScope.KeysNamespaceOf(@namespace).Value, requiresDerivedName: true)
                : connections.GetDatabase(StorageConnectionKind.Namespace, databaseName, eventStore.Value, storageNamespace.Value);
            if (_handle is ReleasableMongoDatabase releasable)
            {
                _client = _handle.Client;
                _database = _suffix.IsNone ? _handle : releasable.WithSuffix(_suffix);
            }
            else
            {
                _standaloneClientRelease = new(databaseName);
                _client = new ReleasableMongoClient(_handle.Client, _standaloneClientRelease);
                _database = _suffix.IsNone ? _handle : new ReleasableMongoDatabase(_handle, _standaloneClientRelease, _suffix);
            }
            return;
        }

        var settings = MongoClientSettings.FromUrl(new MongoUrl(mongoDBOptions.Value.Server));
        if (mongoDBOptions.Value.DirectConnection == true)
        {
            settings.DirectConnection = true;
        }

        // TODO: Performance optimization - separate reads from writes in a clustered setup. Read from secondary.
        // settings.ReadPreference = ReadPreference.SecondaryPreferred;
        var client = clientManager.GetClientFor(settings);
        _handle = client.GetDatabaseByExistingCasing(databaseName);
        _standaloneClientRelease = new(databaseName);
        _client = new ReleasableMongoClient(client, _standaloneClientRelease);
        _database = _suffix.IsNone ? _handle : new ReleasableMongoDatabase(_handle, _standaloneClientRelease, _suffix);
    }

    /// <inheritdoc/>
    public IMongoClient Client
    {
        get
        {
            ThrowIfDisposed();
            return _client;
        }
    }

    /// <summary>Gets the logger for optional index failures and event data consistency warnings.</summary>
    internal ILogger IndexLogger { get; init; } = NullLogger.Instance;

    /// <summary>Gets the kernel shutdown token for background index builds.</summary>
    internal CancellationToken ApplicationStopping { get; init; }

    /// <inheritdoc/>
    public string GetDatabaseName(bool requireRemovable = false)
    {
        ThrowIfDisposed();
        var name = _database.DatabaseNamespace.DatabaseName;
        if (requireRemovable && (!_suffix.IsNone || !string.Equals(name, _requestedDatabaseName, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"Namespace database '{name}' is not owned exclusively by the requested namespace.");
        }

        return name;
    }

    /// <inheritdoc/>
    public IMongoCollection<T> GetCollection<T>(string? name = null)
    {
        ThrowIfDisposed();
        return name switch
        {
            WellKnownCollectionNames.EncryptionKeys or WellKnownCollectionNames.EncryptionKeyErasures => GetEventDataCollection<T>(name),
            null => _database.GetCollection<T>(),
            _ => _database.GetCollection<T>(name)
        };
    }

    /// <inheritdoc/>
    public IMongoCollection<Event> GetEventSequenceCollectionFor(EventSequenceId eventSequenceId) => GetEventSequenceCollection<Event>(eventSequenceId);

    /// <inheritdoc/>
    public IMongoCollection<BsonDocument> GetEventSequenceCollectionAsBsonFor(EventSequenceId eventSequenceId) => GetEventSequenceCollection<BsonDocument>(eventSequenceId);

    /// <inheritdoc/>
    public IMongoCollection<ObserverState> GetObserverStateCollection() => GetCollection<ObserverState>(WellKnownCollectionNames.Observers);

    /// <inheritdoc/>
    public async Task EnsureIndexesForEventSequence(EventSequenceId eventSequenceId)
    {
        ThrowIfDisposed();
        if (_indexedEventSequences.ContainsKey(eventSequenceId))
        {
            return;
        }

        var collection = GetEventSequenceCollectionFor(eventSequenceId);
        var existing = await collection.GetIndexNamesAsync().ConfigureAwait(false);

        foreach (var obsolete in ObsoleteEventIndexNames.Where(existing.Contains))
        {
            await collection.Indexes.DropOneAsync(obsolete).ConfigureAwait(false);
        }

        var missing = DesiredEventIndexes().Where(model => !existing.Contains(model.Options.Name)).ToArray();
        await EnsureRequiredEventIndexes(collection, missing).ConfigureAwait(false);
        if (_indexedEventSequences.TryAdd(eventSequenceId, true))
        {
            var logger = IndexLogger;
            var stopping = ApplicationStopping;
            using var flow = ExecutionContext.SuppressFlow();
            _correlationIndexBuilds[eventSequenceId] = Task.Run(() => EnsureOptionalEventIndexes(collection, missing, logger, stopping), CancellationToken.None);
        }
    }

    /// <inheritdoc/>
    public Task Drop() => Drop(null);

    /// <inheritdoc/>
    public async Task<bool> Drop(Func<Task<bool>>? stillRemoving)
    {
        ThrowIfDisposed();
        _indexedEventSequences.Clear();
        _correlationIndexBuilds.Clear();
        if (!_suffix.IsNone)
        {
            // A branch owns only its suffixed collections; the database is its origin's.
            if (stillRemoving is not null && !await stillRemoving().ConfigureAwait(false))
            {
                return false;
            }

            foreach (var collection in await OwnCollectionNames().ConfigureAwait(false))
            {
                await _database.DropCollectionAsync(collection).ConfigureAwait(false);
            }

            return true;
        }

        var databaseName = _database.DatabaseNamespace.DatabaseName;

        // A database opened by another casing than this namespace's belongs to the namespace that has that casing.
        // Dropping it would delete that namespace's events, so it is kept.
        if (BelongsToAnotherCasing(databaseName))
        {
            return true;
        }

        if (stillRemoving is not null && !await stillRemoving().ConfigureAwait(false))
        {
            return false;
        }

        if (_connections is not null && _handle is ReleasableMongoDatabase)
        {
            // Closes admission and waits for operations already admitted before dropping.
            await _connections.Remove(_handle).ConfigureAwait(false);
            return true;
        }

        await Client.DropDatabaseAsync(databaseName).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> HasEvents()
    {
        ThrowIfDisposed();
        using var names = await _database.ListCollectionNamesAsync().ConfigureAwait(false);
        while (await names.MoveNextAsync().ConfigureAwait(false))
        {
            foreach (var name in names.Current.Where(IsEventCollectionCandidate))
            {
                var collection = GetEventDataCollection<BsonDocument>(name);
                using var events = await collection.FindAsync(
                    FilterDefinition<BsonDocument>.Empty,
                    new FindOptions<BsonDocument, BsonDocument> { Projection = new BsonDocument("_id", 1), Limit = 1, BatchSize = 1 }).ConfigureAwait(false);
                if (await events.AnyAsync().ConfigureAwait(false))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public async Task<bool> HasAnyCollections()
    {
        ThrowIfDisposed();
        return (await OwnCollectionNames().ConfigureAwait(false)).Count > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> HasOwnDatabase()
    {
        if (!_suffix.IsNone)
        {
            // A branch has no database of its own; its data is its suffixed collections.
            return await HasAnyCollections().ConfigureAwait(false);
        }

        using var databases = await Client.ListDatabaseNamesAsync().ConfigureAwait(false);
        return (await databases.ToListAsync().ConfigureAwait(false)).Contains(_requestedDatabaseName, StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _standaloneClientRelease?.Release();
            _standaloneClientRelease?.Dispose();
            _connections?.Release(_handle);
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>
    /// Prepares all desired event indexes for an offline schema command.
    /// </summary>
    /// <param name="collection">The event sequence collection.</param>
    /// <param name="models">The desired index models.</param>
    /// <param name="logger">The logger for optional index failures.</param>
    /// <param name="cancellationToken">Cancellation of offline provisioning.</param>
    /// <returns>The task that ensures the indexes.</returns>
    internal static async Task PrepareEventIndexes(IMongoCollection<Event> collection, IEnumerable<CreateIndexModel<Event>> models, ILogger logger, CancellationToken cancellationToken)
    {
        var existing = await collection.GetIndexNamesAsync(cancellationToken).ConfigureAwait(false);
        var missing = models.Where(model => !existing.Contains(model.Options.Name)).ToArray();
        await EnsureRequiredEventIndexes(collection, missing, cancellationToken).ConfigureAwait(false);
        await EnsureOptionalEventIndexes(collection, missing, logger, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Gets the event indexes shared by runtime and offline provisioning.
    /// </summary>
    /// <returns>The desired named indexes.</returns>
    internal static IEnumerable<CreateIndexModel<Event>> DesiredEventIndexes()
    {
        yield return new(
            Builders<Event>.IndexKeys.Ascending(_ => _.Type).Descending(_ => _.SequenceNumber),
            new CreateIndexOptions { Name = "type_sequenceNumber", Background = true });

        yield return BackgroundEventIndex(Builders<Event>.IndexKeys.Ascending(_ => _.Occurred), "occurred");
        yield return BackgroundEventIndex(Builders<Event>.IndexKeys.Ascending(_ => _.CorrelationId), CorrelationIndexName);

        yield return new(
            Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceType),
            new CreateIndexOptions { Name = "eventSourceType", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId),
            new CreateIndexOptions { Name = "eventStreamId", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceId),
                Builders<Event>.IndexKeys.Ascending(_ => _.Type)),
            new CreateIndexOptions { Name = "eventSourceId_eventTypeId", Background = true });

        yield return ParentHistoryIndex();

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamType),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId)),
            new CreateIndexOptions { Name = "eventStreamType_eventStreamId", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamType),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceType)),
            new CreateIndexOptions { Name = "eventStreamType_eventStreamId_eventSourceType", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceId),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamType),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId)),
            new CreateIndexOptions { Name = "eventSourceId_eventStreamType_eventStreamId", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceId),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamType),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceType)),
            new CreateIndexOptions { Name = "eventSourceId_eventStreamType_eventStreamId_eventSourceType", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceId),
                Builders<Event>.IndexKeys.Ascending(_ => _.Type),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamType),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId)),
            new CreateIndexOptions { Name = "eventSourceId_eventTypeId_eventStreamType_eventStreamId", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceId),
                Builders<Event>.IndexKeys.Ascending(_ => _.Type),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamType),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventStreamId),
                Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceType)),
            new CreateIndexOptions { Name = "eventSourceId_eventTypeId_eventStreamType_eventStreamId_eventSourceType", Background = true });

        yield return new(
            Builders<Event>.IndexKeys.Ascending(x => x.Tags),
            new CreateIndexOptions { Name = "tags" });

        yield return new(
            Builders<Event>.IndexKeys.Combine(
                Builders<Event>.IndexKeys.Ascending("NamedTags.Name"),
                Builders<Event>.IndexKeys.Ascending("NamedTags.Value")),
            new CreateIndexOptions { Name = "namedTags_name_value" });
    }

    /// <summary>
    /// Gets the background build of the optional indexes, the correlation index among them, started by the first use of an event sequence.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <returns>The build, or a completed task when none was started.</returns>
    internal Task CorrelationIndexBuildFor(EventSequenceId eventSequenceId) =>
        _correlationIndexBuilds.TryGetValue(eventSequenceId, out var build) ? build : Task.CompletedTask;

    static Task EnsureRequiredEventIndexes(IMongoCollection<Event> collection, IEnumerable<CreateIndexModel<Event>> missing, CancellationToken cancellationToken = default)
    {
        var required = missing.Where(model => !IsOptionalEventIndex(model)).ToArray();
        return required.Length == 0 ? Task.CompletedTask : collection.Indexes.CreateManyAsync(required, cancellationToken);
    }

    static bool IsOptionalEventIndex(CreateIndexModel<Event> model) =>
        model.Options.Name == CorrelationIndexName || _legacyEventIndexNames.Contains(model.Options.Name);

    static async Task EnsureOptionalEventIndexes(IMongoCollection<Event> collection, IEnumerable<CreateIndexModel<Event>> missing, ILogger logger, CancellationToken cancellationToken)
    {
        foreach (var model in missing.Where(IsOptionalEventIndex))
        {
            try
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                await collection.Indexes.CreateOneAsync(model, cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                if (model.Options.Name == CorrelationIndexName)
                {
                    logger.CorrelationIndexUnavailable(exception, collection.CollectionNamespace.CollectionName);
                }
                else
                {
                    logger.LegacyEventIndexUnavailable(exception, collection.CollectionNamespace.CollectionName, model.Options.Name);
                }
            }
        }
    }

    static CreateIndexModel<Event> BackgroundEventIndex(IndexKeysDefinition<Event> keys, string name) =>
        new(keys, new CreateIndexOptions { Name = name, Background = true });

    static CreateIndexModel<Event> ParentHistoryIndex() => new(
        Builders<Event>.IndexKeys.Combine(
            Builders<Event>.IndexKeys.Ascending(_ => _.EventSourceId),
            Builders<Event>.IndexKeys.Ascending(_ => _.Type),
            Builders<Event>.IndexKeys.Descending(_ => _.SequenceNumber)),
        new CreateIndexOptions { Name = "eventSourceId_eventTypeId_sequenceNumber", Background = true });

    static bool IsEventCollectionCandidate(string name) =>
        !_nonEventCollections.Contains(name) &&
        !name.StartsWith("system.", StringComparison.Ordinal) &&
        name != WellKnownCollectionNames.CapabilityProbe &&
        !name.StartsWith(WellKnownCollectionNames.CapabilityProbePrefix, StringComparison.Ordinal);

    IMongoCollection<T> GetEventSequenceCollection<T>(EventSequenceId eventSequenceId)
    {
        var collection = eventSequenceId.Value;
        ThrowIfDisposed();
        MongoDBCollectionClassification.Register(_database, collection, MongoDBCollectionClassification.EventSequence);
        return GetEventDataCollection<T>(collection);
    }

    IMongoCollection<T> GetEventDataCollection<T>(string name)
    {
        var client = _database.GetNativeClient();
        var effective = EventDataConsistency.ResolveCollection(client.Settings);
        IndexLogger.ReportEventDataConsistency(client, effective);
        return _database.GetCollection<T>(name, effective);
    }

    bool BelongsToAnotherCasing(string databaseName) =>
        !string.Equals(databaseName, _requestedDatabaseName, StringComparison.Ordinal) &&
        string.Equals(databaseName, _requestedDatabaseName, StringComparison.OrdinalIgnoreCase);

    async Task<IReadOnlyList<string>> OwnCollectionNames()
    {
        using var cursor = await _database.ListCollectionNamesAsync().ConfigureAwait(false);
        return await cursor.ToListAsync().ConfigureAwait(false);
    }

    void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
}
