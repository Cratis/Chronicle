// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreDatabase"/>.
/// </summary>
public class EventStoreDatabase : IEventStoreDatabase
{
    readonly IMongoDatabase _database;
    readonly ConcurrentDictionary<(EventStoreNamespaceName Logical, string? Physical), Lazy<IEventStoreNamespaceDatabase>> _eventStoreNamespaceDatabases = new();
    readonly ConcurrentDictionary<string, Lazy<NamespaceLifecycle?>> _baseLocations = new(StringComparer.OrdinalIgnoreCase);
    readonly EventStoreName _eventStore;
    readonly IMongoDBClientManager _clientManager;
    readonly IOptions<MongoDBOptions> _mongoDBOptions;
    readonly IOptions<MongoDBStorageOptions> _storageOptions;
    readonly IMongoDBStorageConnections? _connections;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreDatabase"/> class.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the database is for.</param>
    /// <param name="clientManager"><see cref="IMongoDBClientFactory"/> for working with MongoDB.</param>
    /// <param name="mongoDBOptions"><see cref="Storage"/> configuration.</param>
    /// <param name="storageOptions">Chronicle-specific database naming options.</param>
    /// <param name="connections">Optional <see cref="IMongoDBStorageConnections"/> that resolves where each database is.</param>
    public EventStoreDatabase(
        EventStoreName eventStore,
        IMongoDBClientManager clientManager,
        IOptions<MongoDBOptions> mongoDBOptions,
        IOptions<MongoDBStorageOptions>? storageOptions = null,
        IMongoDBStorageConnections? connections = null)
    {
        _storageOptions = storageOptions ?? Options.Create(new MongoDBStorageOptions());
        _eventStore = eventStore;
        _clientManager = clientManager;
        _mongoDBOptions = mongoDBOptions;
        _connections = connections;

        var databaseName = DatabaseNames.ForEventStore(eventStore, _storageOptions.Value.DatabaseNamePrefix, _storageOptions.Value.SystemDatabaseName);
        if (connections is not null)
        {
            _database = connections.GetDatabase(StorageConnectionKind.EventStore, databaseName, eventStore.Value);
            return;
        }

        var settings = MongoClientSettings.FromUrl(new MongoUrl(mongoDBOptions.Value.Server));
        if (mongoDBOptions.Value.DirectConnection == true)
        {
            settings.DirectConnection = true;
        }

        var client = clientManager.GetClientFor(settings);

        _database = client.GetDatabaseByExistingCasing(databaseName);
    }

    /// <summary>Gets an optional callback that releases the read-model database of a removed namespace.</summary>
    internal Action<EventStoreName, EventStoreNamespaceName>? ReleaseReadModels { get; init; }

    /// <summary>Gets the logger for optional event-sequence index failures.</summary>
    internal ILogger IndexLogger { get; init; } = NullLogger.Instance;

    /// <summary>Gets the kernel shutdown token for background index builds.</summary>
    internal CancellationToken ApplicationStopping { get; init; }

    /// <summary>Gets whether runtime namespace opens consult stored lifetimes.</summary>
    internal bool ResolveNamespaceLifetimes { get; init; }

    /// <inheritdoc/>
    public IMongoCollection<T> GetCollection<T>(string? collectionName = null)
    {
        if (collectionName == null)
        {
            return _database.GetCollection<T>();
        }

        return _database.GetCollection<T>(collectionName);
    }

    /// <inheritdoc/>
    public string? ResolveStorageName(EventStoreNamespaceName name)
    {
        if (!ResolveNamespaceLifetimes) return null;
        return BranchScope.TryParse(name, out var scope)
            ? NamespaceDataLocation.ResolveScope(scope, ReadBase(scope.Namespace))
            : ReadBase(name)?.StorageName;
    }

    /// <inheritdoc/>
    public async Task<T> AtCheckpoint<T>(NamespaceLifecycle checkpoint, Func<IEventStoreNamespaceDatabase, Task<T>> operation)
    {
        // Do not consult current state or evict the live handle when using an old physical location.
        using var pinned = Open(checkpoint.Namespace, checkpoint.StorageName);
        return await operation(pinned).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>?> GetNamespaceDatabaseInventory(EventStoreNamespaceName name) => _connections switch
    {
        MongoDBStorageConnections routed => routed.GetNamespaceDatabaseInventory(_eventStore, name),
        null => MongoDBStorageConnections.GetDatabaseInventory(_database.Client),
        _ => Task.FromResult<IReadOnlyList<string>?>(null)
    };

    /// <inheritdoc/>
    public string? ComposedCandidate(EventStoreNamespaceName candidate)
    {
        try
        {
            var physical = DatabaseNames.ForPhysicalEventStoreNamespace(_eventStore, candidate, _storageOptions.Value.DatabaseNamePrefix, _storageOptions.Value.SystemDatabaseName);
            return DatabaseNames.FitsScopeSuffix(physical) ? physical : null;
        }
        catch (InvalidDatabaseName)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public IEventStoreNamespaceDatabase GetNamespaceDatabase(EventStoreNamespaceName @namespace)
    {
        var key = (@namespace, ResolveStorageName(@namespace));
        var database = _eventStoreNamespaceDatabases.GetOrAdd(
            key,
            static (location, owner) => new Lazy<IEventStoreNamespaceDatabase>(
                () => owner.Open(location.Logical, location.Physical), LazyThreadSafetyMode.ExecutionAndPublication),
            this);
        try
        {
            var value = database.Value;
            if (!_eventStoreNamespaceDatabases.TryGetValue(key, out var current) || !ReferenceEquals(database, current))
            {
                (value as IDisposable)?.Dispose();
                throw new ObjectDisposedException(nameof(EventStoreNamespaceDatabase));
            }

            return value;
        }
        catch
        {
            _eventStoreNamespaceDatabases.TryRemove(KeyValuePair.Create(key, database));
            throw;
        }
    }

    /// <inheritdoc/>
    public void ForgetNamespace(EventStoreNamespaceName @namespace)
    {
        _baseLocations.TryRemove(@namespace.Value, out _);
        try
        {
            foreach (var key in _eventStoreNamespaceDatabases.Keys)
            {
                if (key.Logical == @namespace || (ResolveNamespaceLifetimes && SharesLocation(key.Logical, @namespace)))
                {
                    if (_eventStoreNamespaceDatabases.TryRemove(key, out var database) && database.IsValueCreated)
                    {
                        (database.Value as IDisposable)?.Dispose();
                    }
                }
            }
        }
        finally
        {
            ReleaseReadModels?.Invoke(_eventStore, @namespace);
        }
    }

    static bool SharesLocation(EventStoreNamespaceName candidate, EventStoreNamespaceName released) =>
        string.Equals(candidate.Value, released.Value, StringComparison.OrdinalIgnoreCase) ||
        (BranchScope.TryParse(candidate, out var scope) && string.Equals(scope.Namespace.Value, released.Value, StringComparison.OrdinalIgnoreCase));

    EventStoreNamespaceDatabase Open(EventStoreNamespaceName logical, string? physical) =>
        new(_eventStore, logical, _clientManager, _mongoDBOptions, _storageOptions, _connections, physical)
        {
            IndexLogger = IndexLogger,
            ApplicationStopping = ApplicationStopping
        };

    NamespaceLifecycle? ReadBase(EventStoreNamespaceName name)
    {
        var result = _baseLocations.GetOrAdd(name.Value, Read);

        Lazy<NamespaceLifecycle?> Read(string key) => new(
            () => new NamespaceLifecycleStorage(GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles)).Get(key).GetAwaiter().GetResult(),
            LazyThreadSafetyMode.ExecutionAndPublication);
        try
        {
            return result.Value;
        }
        finally
        {
            if (!result.IsValueCreated || result.Value?.Status != NamespaceLifecycleStatus.Open)
            {
                _baseLocations.TryRemove(KeyValuePair.Create(name.Value, result));
            }
        }
    }
}
