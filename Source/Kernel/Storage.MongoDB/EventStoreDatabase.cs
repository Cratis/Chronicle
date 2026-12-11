// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreDatabase"/>.
/// </summary>
public class EventStoreDatabase : IEventStoreDatabase
{
    readonly IMongoDatabase _database;
    readonly ConcurrentDictionary<EventStoreNamespaceName, Lazy<IEventStoreNamespaceDatabase>> _eventStoreNamespaceDatabases = new();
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
    public IEventStoreNamespaceDatabase GetNamespaceDatabase(EventStoreNamespaceName @namespace)
    {
        var database = _eventStoreNamespaceDatabases.GetOrAdd(
            @namespace,
            static (name, owner) => new Lazy<IEventStoreNamespaceDatabase>(
                () => new EventStoreNamespaceDatabase(owner._eventStore, name, owner._clientManager, owner._mongoDBOptions, owner._storageOptions, owner._connections)
                {
                    IndexLogger = owner.IndexLogger,
                    ApplicationStopping = owner.ApplicationStopping
                },
                LazyThreadSafetyMode.ExecutionAndPublication),
            this);
        try
        {
            var value = database.Value;
            if (!_eventStoreNamespaceDatabases.TryGetValue(@namespace, out var current) || !ReferenceEquals(database, current))
            {
                (value as IDisposable)?.Dispose();
                throw new ObjectDisposedException(nameof(EventStoreNamespaceDatabase));
            }

            return value;
        }
        catch
        {
            _eventStoreNamespaceDatabases.TryRemove(KeyValuePair.Create(@namespace, database));
            throw;
        }
    }

    /// <inheritdoc/>
    public void ForgetNamespace(EventStoreNamespaceName @namespace)
    {
        try
        {
            if (_eventStoreNamespaceDatabases.TryRemove(@namespace, out var database) && database.IsValueCreated)
            {
                (database.Value as IDisposable)?.Dispose();
            }
        }
        finally
        {
            ReleaseReadModels?.Invoke(_eventStore, @namespace);
        }
    }
}
