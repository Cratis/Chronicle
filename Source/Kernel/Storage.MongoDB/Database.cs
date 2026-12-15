// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.MongoDB;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IDatabase"/>.
/// </summary>
public class Database : IDatabase
{
    readonly IMongoDatabase _database;
    readonly ConcurrentDictionary<EventStoreName, Lazy<IEventStoreDatabase>> _eventStoreDatabases = new();
    readonly ConcurrentDictionary<(EventStoreName EventStore, EventStoreNamespaceName Namespace), Lazy<IMongoDatabase>> _readModelDatabases = new();
    readonly IMongoDBClientManager _clientManager;
    readonly IOptions<MongoDBOptions> _mongoDBOptions;
    readonly IOptions<MongoDBStorageOptions> _storageOptions;
    readonly IMongoDBStorageConnections? _connections;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreDatabase"/> class.
    /// </summary>
    /// <param name="clientManager"><see cref="IMongoDBClientManager"/> for working with MongoDB.</param>
    /// <param name="mongoDBOptions"><see cref="Storage"/> configuration.</param>
    /// <param name="customSerializers"><see cref="ICustomSerializers"/> for registering custom serializers.</param>
    /// <param name="storageOptions">Chronicle-specific database naming options.</param>
    /// <param name="connections">Optional <see cref="IMongoDBStorageConnections"/> that resolves where each database is.</param>
    public Database(
        IMongoDBClientManager clientManager,
        IOptions<MongoDBOptions> mongoDBOptions,
        ICustomSerializers customSerializers,
        IOptions<MongoDBStorageOptions>? storageOptions = null,
        IMongoDBStorageConnections? connections = null)
    {
        customSerializers.Register();

        _storageOptions = storageOptions ?? Options.Create(new MongoDBStorageOptions());
        _clientManager = clientManager;
        _mongoDBOptions = mongoDBOptions;
        _connections = connections;

        var databaseName = DatabaseNames.WithPrefix(WellKnownDatabaseNames.Chronicle, _storageOptions.Value.DatabaseNamePrefix);
        if (connections is not null)
        {
            _database = connections.GetDatabase(StorageConnectionKind.Cluster, databaseName);
            return;
        }

        var url = new MongoUrl(mongoDBOptions.Value.Server);
        var settings = MongoClientSettings.FromUrl(url);
        if (mongoDBOptions.Value.DirectConnection == true)
        {
            settings.DirectConnection = true;
        }
        var client = clientManager.GetClientFor(settings);
        _database = client.GetDatabase(databaseName);
    }

    ILogger<EventStoreNamespaceDatabase> IndexLogger { get; init; } = NullLogger<EventStoreNamespaceDatabase>.Instance;

    CancellationToken ApplicationStopping { get; init; }

    bool ResolveNamespaceLifetimes { get; init; }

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
    public IEventStoreDatabase GetEventStoreDatabase(EventStoreName eventStore)
    {
        var database = _eventStoreDatabases.GetOrAdd(
            eventStore,
            static (name, owner) => new Lazy<IEventStoreDatabase>(
                () => new EventStoreDatabase(name, owner._clientManager, owner._mongoDBOptions, owner._storageOptions, owner._connections)
                {
                    ReleaseReadModels = owner.ForgetReadModels,
                    ResolveNamespaceLifetimes = owner.ResolveNamespaceLifetimes,
                    IndexLogger = owner.IndexLogger,
                    ApplicationStopping = owner.ApplicationStopping
                },
                LazyThreadSafetyMode.ExecutionAndPublication),
            this);
        try
        {
            return database.Value;
        }
        catch
        {
            _eventStoreDatabases.TryRemove(KeyValuePair.Create(eventStore, database));
            throw;
        }
    }

    /// <inheritdoc/>
    public IMongoDatabase GetReadModelDatabase(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        var key = (eventStore, @namespace);
        var database = _readModelDatabases.GetOrAdd(
            key,
            static (names, owner) => new Lazy<IMongoDatabase>(
                () => owner.OpenReadModelDatabase(names.EventStore, names.Namespace),
                LazyThreadSafetyMode.ExecutionAndPublication),
            this);
        try
        {
            var value = database.Value;
            if (!_readModelDatabases.TryGetValue(key, out var current) || !ReferenceEquals(database, current))
            {
                // A removal can evict the Lazy while the connection is opening, before it has a value to release.
                _connections?.Release(value);
                throw new ObjectDisposedException(nameof(IMongoDatabase));
            }

            return value;
        }
        catch
        {
            _readModelDatabases.TryRemove(KeyValuePair.Create(key, database));
            throw;
        }
    }

    /// <summary>Creates the database with its optional index logger.</summary>
    /// <param name="provider">The service provider.</param>
    /// <returns>The configured database.</returns>
    internal static Database Create(IServiceProvider provider) => new(
        provider.GetRequiredService<IMongoDBClientManager>(),
        provider.GetRequiredService<IOptions<MongoDBOptions>>(),
        provider.GetRequiredService<ICustomSerializers>(),
        provider.GetService<IOptions<MongoDBStorageOptions>>(),
        provider.GetService<IMongoDBStorageConnections>())
    {
        ResolveNamespaceLifetimes = provider.GetService<IOptions<ChronicleOptions>>()?.Value?.Features.SeparateRecreatedNamespaceData == true,
        IndexLogger = provider.GetService<ILogger<EventStoreNamespaceDatabase>>() ?? NullLogger<EventStoreNamespaceDatabase>.Instance,
        ApplicationStopping = provider.GetService<IHostApplicationLifetime>()?.ApplicationStopping ?? CancellationToken.None
    };

    /// <summary>Releases the cached read-model database of a removed namespace.</summary>
    /// <param name="eventStore">The event store of the namespace.</param>
    /// <param name="namespace">The removed namespace.</param>
    internal void ForgetReadModels(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        if (_readModelDatabases.TryRemove((eventStore, @namespace), out var database) && database.IsValueCreated)
        {
            _connections?.Release(database.Value);
        }
    }

    IMongoDatabase OpenReadModelDatabase(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        var databaseName = DatabaseNames.ForReadModels(eventStore, @namespace, _storageOptions.Value.DatabaseNamePrefix, _storageOptions.Value.SystemDatabaseName);
        if (_connections is not null)
        {
            return _connections.GetDatabase(StorageConnectionKind.ReadModels, databaseName, eventStore.Value, @namespace.Value);
        }

        var settings = MongoClientSettings.FromUrl(new MongoUrl(_mongoDBOptions.Value.Server));
        if (_mongoDBOptions.Value.DirectConnection == true)
        {
            settings.DirectConnection = true;
        }

        var client = _clientManager.GetClientFor(settings);
        return client.GetDatabaseByExistingCasing(databaseName);
    }
}
