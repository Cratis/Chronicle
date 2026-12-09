// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBStorageConnections"/>.
/// </summary>
/// <remarks>
/// Without configured connection resolution every database is on the configured server, under the name Chronicle
/// derives — exactly as before. With it, a resolved connection string replaces the server, a resolved database the
/// derived name, and a resolved identity becomes the credential: a user name and password for SCRAM, an access token
/// for MONGODB-OIDC, refreshed by the driver through the resolver. The cluster database always stays the configured
/// one; only its identity is resolved.
/// </remarks>
/// <param name="mongoDBOptions">The <see cref="IOptions{TOptions}"/> for <see cref="MongoDBOptions"/>.</param>
/// <param name="resolution">The <see cref="IStorageConnectionResolution"/>.</param>
/// <param name="clientManager">The <see cref="IMongoDBClientManager"/>.</param>
/// <param name="logger">Optional <see cref="ILogger"/> for when a server's databases cannot be listed.</param>
public class MongoDBStorageConnections(
    IOptions<MongoDBOptions> mongoDBOptions,
    IStorageConnectionResolution resolution,
    IMongoDBClientManager clientManager,
    ILogger<MongoDBStorageConnections>? logger = null) : IMongoDBStorageConnections
{
    readonly Lock _gate = new();
    readonly Dictionary<string, Scope> _scopes = [];
    readonly Dictionary<IMongoDatabase, (IMongoClient Client, string? ScopeKey)> _handles = new(ReferenceEqualityComparer.Instance);
    readonly ConnectionPurpose _purpose = ConnectionPurpose.Runtime;

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDBStorageConnections"/> class for an explicit connection purpose.
    /// </summary>
    /// <param name="mongoDBOptions">The MongoDB options.</param>
    /// <param name="resolution">The storage connection resolution.</param>
    /// <param name="clientManager">The MongoDB client manager.</param>
    /// <param name="purpose">The purpose of the connection identity.</param>
    internal MongoDBStorageConnections(IOptions<MongoDBOptions> mongoDBOptions, IStorageConnectionResolution resolution, IMongoDBClientManager clientManager, ConnectionPurpose purpose)
        : this(mongoDBOptions, resolution, clientManager)
    {
        _purpose = purpose;
    }

    /// <inheritdoc/>
    public IMongoDatabase GetDatabase(StorageConnectionKind kind, string derivedName, string eventStore = "", string @namespace = "")
    {
        var configured = new MongoUrl(mongoDBOptions.Value.Server);
        if (!resolution.IsConfigured)
        {
            return Acquire(kind, derivedName, WithDirectConnection(MongoClientSettings.FromUrl(configured)), scopeKey: null);
        }

        var resolver = resolution.Resolver;
        var request = resolution.RequestFor(_purpose, kind, eventStore, @namespace);

        // Synchronous opens can wait for uncached resolution. The event store, namespace and read-model caches
        // make opens single-flight per cached handle.
        var resolved = resolution.Resolve(_purpose, kind, eventStore, @namespace).GetAwaiter().GetResult();

        var key = request.ToKey();
        MongoDBConnectionResolutionHooks hooks;
        lock (_gate)
        {
            if (!_scopes.TryGetValue(key, out var scope))
            {
                scope = new(new(resolver, request, TimeProvider.System));
                _scopes.Add(key, scope);
            }

            scope.References++;
            hooks = scope.Hooks;
        }

        try
        {
            var settings = WithDirectConnection(resolved.ToMongoClientSettings(configured, hooks));
            settings.ClusterConfigurator = hooks.ConfigureCluster;
            return Acquire(kind, resolved.Database ?? derivedName, settings, key);
        }
        catch
        {
            lock (_gate)
            {
                ReleaseScope(key);
            }

            throw;
        }
    }

    /// <inheritdoc/>
    public void Release(IMongoDatabase database)
    {
        IMongoClient client;
        MongoDatabaseRelease release;
        lock (_gate)
        {
            if (!_handles.Remove(database, out var handle))
            {
                return;
            }

            // Invalidate handed-out collections even if another handle keeps the shared client alive.
            release = ((ReleasableMongoDatabase)database).Release;
            release.Release();
            (client, var scopeKey) = handle;
            ReleaseScope(scopeKey);
        }

        try
        {
            release.NotifyReleased();
        }
        finally
        {
            release.Dispose();
            clientManager.Release(client);
        }
    }

    ReleasableMongoDatabase Acquire(StorageConnectionKind kind, string name, MongoClientSettings settings, string? scopeKey)
    {
        var client = clientManager.Acquire(settings);
        try
        {
            return TrackDatabase(Open(client, kind, name), client, name, scopeKey);
        }
        catch
        {
            clientManager.Release(client);
            throw;
        }
    }

    ReleasableMongoDatabase TrackDatabase(IMongoDatabase native, IMongoClient client, string name, string? scopeKey)
    {
#pragma warning disable CA2000 // Tracked by Release after registration; disposed on failure below.
        var release = new MongoDatabaseRelease(name);
#pragma warning restore CA2000
        try
        {
            var database = new ReleasableMongoDatabase(native, release);
            lock (_gate)
            {
                _handles.Add(database, (client, scopeKey));
            }
            return database;
        }
        catch
        {
            release.Dispose();
            throw;
        }
    }

    void ReleaseScope(string? key)
    {
        if (key is not null && --_scopes[key].References == 0)
        {
            _scopes.Remove(key);
        }
    }

    IMongoDatabase Open(IMongoClient client, StorageConnectionKind kind, string name) =>
        kind == StorageConnectionKind.Cluster

            // The cluster database is named by configuration alone and opened while services are constructed, where
            // nothing may wait on the server. Event store and namespace databases take the casing they already have.
            ? client.GetDatabase(name)
            : client.GetDatabaseByExistingCasing(name, logger);

    MongoClientSettings WithDirectConnection(MongoClientSettings settings)
    {
        if (mongoDBOptions.Value.DirectConnection == true)
        {
            settings.DirectConnection = true;
        }

        return settings;
    }

    sealed class Scope(MongoDBConnectionResolutionHooks hooks)
    {
        public MongoDBConnectionResolutionHooks Hooks { get; } = hooks;

        public int References { get; set; }
    }
}
