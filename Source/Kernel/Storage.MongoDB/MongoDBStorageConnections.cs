// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts;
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
    readonly Dictionary<IMongoDatabase, Handle> _handles = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<IMongoDatabase, Retiring> _retiring = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<PhysicalDatabase, Task> _removals = [];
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

    /// <summary>
    /// Gets how long a removal waits for admitted operations to finish before it gives up.
    /// </summary>
    internal TimeSpan RemovalDrainTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the time provider that measures the drain timeout.
    /// </summary>
    internal TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>
    /// Gets or sets a seam that runs while a removal settles its outcome, so specs can interleave another removal deterministically.
    /// </summary>
    internal Action? WhileSettlingRemoval { get; set; }

    /// <summary>
    /// Gets how many released handles are still waiting for their admitted operations to finish.
    /// </summary>
    internal int RetiringCount
    {
        get
        {
            lock (_gate)
            {
                return _retiring.Count;
            }
        }
    }

    /// <inheritdoc/>
    public IMongoDatabase GetDatabase(StorageConnectionKind kind, string derivedName, string eventStore = "", string @namespace = "") =>
        GetDatabase(kind, derivedName, eventStore, @namespace, requiresDerivedName: false);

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

            // Operations admitted before the release may still be running; a removal of the database must wait for them.
            var drained = release.Close();
            if (!drained.IsCompleted)
            {
                // Scheduled here, once, so a drain that completes while the release callbacks run still retires the handle.
                var retiring = new Retiring(handle.Database);
                _retiring.Add(database, retiring);

                // The drain completes from the admission word, which outlives the disposed lifetime source.
#pragma warning disable CA2025
                retiring.Cleanup = Retire(database, drained);
#pragma warning restore CA2025
            }

            client = handle.Client;
            ReleaseScope(handle.ScopeKey);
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

    /// <inheritdoc/>
    public Task Remove(IMongoDatabase database)
    {
        Removal removal;
        lock (_gate)
        {
            if (!_handles.TryGetValue(database, out var handle))
            {
                return Task.FromException(new ObjectDisposedException(nameof(database), "The MongoDB database handle is not open on these connections."));
            }

            // One removal per physical database: a concurrent removal awaits the same outcome and never drops or reopens.
            if (_removals.TryGetValue(handle.Database, out var running))
            {
                return running;
            }

            removal = BeginRemoval(handle);
            _removals.Add(handle.Database, removal.Completion.Task);
        }

        _ = Run(removal);
        return removal.Completion.Task;
    }

    /// <summary>Gets the database name listing if the identity can prove it is complete.</summary>
    /// <param name="client">The routed Mongo client.</param>
    /// <returns>All database names, or null when full listing is unauthorized.</returns>
    internal static async Task<IReadOnlyList<string>?> GetDatabaseInventory(IMongoClient client)
    {
        try
        {
            using var names = await client.ListDatabaseNamesAsync(new ListDatabaseNamesOptions { AuthorizedDatabases = false }).ConfigureAwait(false);
            return await names.ToListAsync().ConfigureAwait(false);
        }
        catch (MongoCommandException error) when (error.Code == 13)
        {
            // An authorized-only listing cannot prove that a candidate is unused.
            return null;
        }
    }

    /// <summary>
    /// Returns a task that completes when every scheduled retirement has forgotten its handle.
    /// </summary>
    /// <returns>The task.</returns>
    internal Task WhenRetired()
    {
        lock (_gate)
        {
            return Task.WhenAll(_retiring.Values.Select(_ => _.Cleanup ?? Task.CompletedTask));
        }
    }

    /// <summary>Opens a database without accepting an override that would alias a separated namespace.</summary>
    /// <param name="kind">The connection kind.</param>
    /// <param name="derivedName">The derived database name.</param>
    /// <param name="eventStore">The logical event store.</param>
    /// <param name="namespace">The logical namespace for routing.</param>
    /// <param name="requiresDerivedName">Whether a database override would be unsafe.</param>
    /// <returns>The routed database handle.</returns>
    /// <exception cref="InvalidOperationException">A database override aliases a separated namespace.</exception>
    internal IMongoDatabase GetDatabase(StorageConnectionKind kind, string derivedName, string eventStore, string @namespace, bool requiresDerivedName)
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
        if (requiresDerivedName && resolved.Database is not null)
        {
            throw new InvalidOperationException("A database override cannot be applied to a separated namespace location.");
        }

        var key = request.ToKey();
        Scope scope;
        lock (_gate)
        {
            if (!_scopes.TryGetValue(key, out scope!))
            {
                scope = new(new(resolver, request, TimeProvider.System), new(resolver, request));
                _scopes.Add(key, scope);
            }

            scope.References++;
        }

        try
        {
            var settings = WithDirectConnection(resolved.ToMongoClientSettings(configured, scope.Hooks));
            settings.ClusterConfigurator = scope.Listener.ConfigureCluster;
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

    /// <summary>Lists the actual routed server and, if different, the configured job server.</summary>
    /// <param name="store">The logical event store.</param>
    /// <param name="name">The logical namespace.</param>
    /// <returns>All names to check, or null when separation cannot be verified.</returns>
    internal async Task<IReadOnlyList<string>?> GetNamespaceDatabaseInventory(EventStoreName store, EventStoreNamespaceName name)
    {
        var configured = new MongoUrl(mongoDBOptions.Value.Server);
        var configuredSettings = WithDirectConnection(MongoClientSettings.FromUrl(configured));
        var settings = configuredSettings;
        if (resolution.IsConfigured)
        {
            var resolved = await resolution.Resolve(_purpose, StorageConnectionKind.Namespace, store.Value, name.Value).ConfigureAwait(false);
            if (resolved.Database is not null) return null;
            var request = resolution.RequestFor(_purpose, StorageConnectionKind.Namespace, store.Value, name.Value);
            settings = WithDirectConnection(resolved.ToMongoClientSettings(configured, new MongoDBConnectionResolutionHooks(resolution.Resolver, request, TimeProvider.System)));
        }

        var client = clientManager.Acquire(settings);
        try
        {
            var names = await GetDatabaseInventory(client).ConfigureAwait(false);
            if (names is null || PhysicalDatabase.DeploymentOf(settings) == PhysicalDatabase.DeploymentOf(configuredSettings)) return names;

            // Shared jobs still use the configured server even when namespace data is routed.
            var jobs = clientManager.Acquire(configuredSettings);
            try
            {
                var jobNames = await GetDatabaseInventory(jobs).ConfigureAwait(false);
                return jobNames is null ? null : names.Concat(jobNames).ToArray();
            }
            finally
            {
                clientManager.Release(jobs);
            }
        }
        finally
        {
            clientManager.Release(client);
        }
    }

    Removal BeginRemoval(Handle handle)
    {
        var removal = new Removal(handle.Database, handle.Client, handle.Name);

        // Every handle on the physical database, including released ones whose admitted operations are still running.
        var open = _handles.Where(_ => _.Value.Database == handle.Database).Select(_ => _.Key);
        var retiring = _retiring.Where(_ => _.Value.Database == handle.Database).Select(_ => _.Key);
        foreach (var tracked in open.Concat(retiring))
        {
            var release = ((ReleasableMongoDatabase)tracked).Release;
            removal.Releases.Add(release);
            removal.Drains.Add(release.Close());
        }

        return removal;
    }

    async Task Run(Removal removal)
    {
        Exception? failure = null;
        try
        {
            await DrainAndDrop(removal).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        // The outcome is published and the tombstone cleared in one step: a removal arriving before it shares the outcome,
        // and continuations run asynchronously, so whoever observes the outcome can open the database again right after.
        lock (_gate)
        {
            if (failure is null)
            {
                removal.Completion.SetResult();
            }
            else
            {
                removal.Completion.SetException(failure);
            }

            WhileSettlingRemoval?.Invoke();
            _removals.Remove(removal.Database);
        }
    }

    async Task DrainAndDrop(Removal removal)
    {
        try
        {
            await Task.WhenAll(removal.Drains).WaitAsync(RemovalDrainTimeout, Time).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            Reopen(removal);
            logger?.RemovalDrainTimedOut(removal.Name, RemovalDrainTimeout, removal.Releases.Sum(_ => _.Admitted));
            throw new DatabaseRemovalTimedOut(removal.Name, RemovalDrainTimeout);
        }

        try
        {
            // The wrapper client refuses while admission is closed; the native client performs the drop.
            await removal.Client.DropDatabaseAsync(removal.Name).ConfigureAwait(false);
        }
        catch
        {
            // The database may be gone all the same, as the reply can be lost. The handles serve again here; the namespace
            // lifecycle above treats the outcome as unknown: it does not reissue the drop and requires recovery.
            Reopen(removal);
            throw;
        }
    }

    void Reopen(Removal removal)
    {
        lock (_gate)
        {
            foreach (var release in removal.Releases)
            {
                release.Reopen();
            }
        }
    }

    async Task Retire(IMongoDatabase database, Task drained)
    {
        await drained.ConfigureAwait(false);
        lock (_gate)
        {
            _retiring.Remove(database);
        }
    }

    ReleasableMongoDatabase Acquire(StorageConnectionKind kind, string name, MongoClientSettings settings, string? scopeKey)
    {
        var client = clientManager.Acquire(settings);
        try
        {
            return TrackDatabase(Open(client, kind, name), client, new(PhysicalDatabase.DeploymentOf(settings), name), scopeKey);
        }
        catch
        {
            clientManager.Release(client);
            throw;
        }
    }

    ReleasableMongoDatabase TrackDatabase(IMongoDatabase native, IMongoClient client, PhysicalDatabase requested, string? scopeKey)
    {
        // Opening resolves the casing the database already has on the server; that is the database a removal drops.
        var name = native.DatabaseNamespace?.DatabaseName ?? requested.Name;
        var physical = requested with { Name = name };
#pragma warning disable CA2000 // Tracked by Release after registration; disposed on failure below.
        var release = new MongoDatabaseRelease(name);
#pragma warning restore CA2000
        try
        {
            var database = new ReleasableMongoDatabase(native, release);
            lock (_gate)
            {
                if (_removals.ContainsKey(physical))
                {
                    throw new ObjectDisposedException(name, "The MongoDB database is being removed.");
                }

                _handles.Add(database, new(client, scopeKey, physical, name));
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
            var scope = _scopes[key];
            _scopes.Remove(key);
            if (clientManager is MongoDBClientManager manager)
            {
                manager.Unregister(scope.Listener);
            }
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

    /// <summary>
    /// Identifies a database on a server: the deployment's endpoints and the database's name, which MongoDB keeps unique
    /// regardless of casing.
    /// </summary>
    /// <param name="Deployment">The deployment's endpoints.</param>
    /// <param name="Name">The database name as opened.</param>
    readonly record struct PhysicalDatabase(string Deployment, string Name)
    {
        public static string DeploymentOf(MongoClientSettings settings) =>
            string.Join('#', settings.Servers.Select(server => $"{server.Host}:{server.Port}").Order(StringComparer.Ordinal));

        public bool Equals(PhysicalDatabase other) =>
            string.Equals(Deployment, other.Deployment, StringComparison.Ordinal) &&
            string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode() =>
            HashCode.Combine(StringComparer.Ordinal.GetHashCode(Deployment), StringComparer.OrdinalIgnoreCase.GetHashCode(Name));
    }

    sealed class Scope(MongoDBConnectionResolutionHooks hooks, MongoDBAuthenticationFailureListener listener)
    {
        public MongoDBConnectionResolutionHooks Hooks { get; } = hooks;

        public MongoDBAuthenticationFailureListener Listener { get; } = listener;

        public int References { get; set; }
    }

    sealed class Retiring(PhysicalDatabase database)
    {
        public PhysicalDatabase Database { get; } = database;

        public Task? Cleanup { get; set; }
    }

    sealed record Handle(IMongoClient Client, string? ScopeKey, PhysicalDatabase Database, string Name);

    sealed class Removal(PhysicalDatabase database, IMongoClient client, string name)
    {
        public PhysicalDatabase Database { get; } = database;

        public IMongoClient Client { get; } = client;

        public string Name { get; } = name;

        public List<MongoDatabaseRelease> Releases { get; } = [];

        public List<Task> Drains { get; } = [];

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
