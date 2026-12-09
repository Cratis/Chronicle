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
    readonly Dictionary<IMongoDatabase, Handle> _handles = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<IMongoDatabase, Retiring> _retiring = new(ReferenceEqualityComparer.Instance);
    readonly List<Removal> _removals = [];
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

    enum DeploymentMatch
    {
        Different = 0,
        Same = 1,
        Unknown = 2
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

            // Operations admitted before the release may still be running; a removal of the database must wait for them.
            var drained = release.Close();
            if (!drained.IsCompleted)
            {
                // Scheduled here, once, so a drain that completes while the release callbacks run still retires the handle.
                var retiring = new Retiring(handle);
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
        Removal? removal;
        lock (_gate)
        {
            if (!_handles.TryGetValue(database, out var handle))
            {
                return Task.FromException(new ObjectDisposedException(nameof(database), "The MongoDB database handle is not open on these connections."));
            }

            // One removal per physical database: a concurrent removal awaits the same outcome and never drops or reopens.
            if (!TryFindRemoval(handle, out var running))
            {
                return Task.FromException(new DatabaseDeploymentNotIdentified(handle.Name));
            }

            if (running is { DropOutcomeUnknown: false })
            {
                return running.Completion.Task;
            }

            // An earlier drop may have been applied, so the handles stayed closed: the retry resumes at the drop.
            removal = running is null ? BeginRemoval(handle) : Removal.ResumingDropOf(running, handle);
            if (removal is null)
            {
                return Task.FromException(new DatabaseDeploymentNotIdentified(handle.Name));
            }

            if (running is not null)
            {
                _removals.Remove(running);
            }

            _removals.Add(removal);
        }

        _ = Run(removal);
        return removal.Completion.Task;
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

    static DeploymentMatch Match(Handle handle, Handle other)
    {
        if (!string.Equals(handle.Name, other.Name, StringComparison.OrdinalIgnoreCase))
        {
            return DeploymentMatch.Different;
        }

        // One client, or the same seeds, reach one deployment. Otherwise only the deployments themselves can tell.
        if (ReferenceEquals(handle.Client, other.Client) || string.Equals(handle.Seeds, other.Seeds, StringComparison.Ordinal))
        {
            return DeploymentMatch.Same;
        }

        if (MongoDBDeployment.Of(handle.Client) is not { } deployment || MongoDBDeployment.Of(other.Client) is not { } otherDeployment)
        {
            return DeploymentMatch.Unknown;
        }

        return deployment.IsSameAs(otherDeployment) ? DeploymentMatch.Same : DeploymentMatch.Different;
    }

    static string SeedsOf(MongoClientSettings settings) =>
        string.Join('#', settings.Servers.Select(server => $"{server.Host}:{server.Port}").Order(StringComparer.Ordinal));

    /// <summary>
    /// Finds the removal running for the handle's physical database.
    /// </summary>
    /// <param name="handle">The handle to remove the database of.</param>
    /// <param name="running">The running removal, or null when there is none.</param>
    /// <returns>False when a removal of the same name runs through a deployment that cannot be told apart.</returns>
    bool TryFindRemoval(Handle handle, out Removal? running)
    {
        running = null;
        foreach (var removal in _removals)
        {
            switch (Match(removal.Handle, handle))
            {
                case DeploymentMatch.Same:
                    running = removal;
                    return true;
                case DeploymentMatch.Unknown:
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Closes every handle on the handle's physical database, including released ones whose admitted operations are still running.
    /// </summary>
    /// <param name="handle">The handle to remove the database of.</param>
    /// <returns>The removal, or null, having closed nothing, when a handle of the same name is open through a deployment that cannot be told apart.</returns>
    Removal? BeginRemoval(Handle handle)
    {
        var tracked = new List<IMongoDatabase>();
        var open = _handles.Select(_ => (Database: _.Key, Handle: _.Value));
        var retiring = _retiring.Select(_ => (Database: _.Key, _.Value.Handle));
        foreach (var (database, other) in open.Concat(retiring))
        {
            switch (Match(handle, other))
            {
                case DeploymentMatch.Same:
                    tracked.Add(database);
                    break;
                case DeploymentMatch.Unknown:
                    return null;
            }
        }

        var removal = new Removal(handle);
        foreach (var database in tracked)
        {
            var release = ((ReleasableMongoDatabase)database).Release;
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

            // A drop that may have been applied keeps its tombstone, so the database cannot be opened until a retry drops it.
            if (!removal.DropOutcomeUnknown)
            {
                _removals.Remove(removal);
            }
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
        catch (Exception error) when (!removal.Resumed && DatabaseDropFailures.WasNotApplied(error))
        {
            // Nothing was dropped, so the handles serve again and a retry reads through them before it drops.
            Reopen(removal);
            throw;
        }
        catch (Exception error)
        {
            // All or part of the database may be gone: reopened handles could serve a partial database or recreate it.
            // Once resumed, even a refused retry cannot tell whether the earlier drop was applied.
            removal.DropOutcomeUnknown = true;
            logger?.RemovalDropOutcomeUnknown(removal.Name, error);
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
            return TrackDatabase(Open(client, kind, name), client, SeedsOf(settings), name, scopeKey);
        }
        catch
        {
            clientManager.Release(client);
            throw;
        }
    }

    ReleasableMongoDatabase TrackDatabase(IMongoDatabase native, IMongoClient client, string seeds, string requestedName, string? scopeKey)
    {
        // Opening resolves the casing the database already has on the server; that is the database a removal drops.
        var name = native.DatabaseNamespace?.DatabaseName ?? requestedName;
        var handle = new Handle(client, scopeKey, seeds, name);
#pragma warning disable CA2000 // Tracked by Release after registration; disposed on failure below.
        var release = new MongoDatabaseRelease(name);
#pragma warning restore CA2000
        try
        {
            var database = new ReleasableMongoDatabase(native, release);
            lock (_gate)
            {
                // Refused also when the deployment cannot be told apart from the one being removed.
                if (_removals.Exists(_ => Match(_.Handle, handle) != DeploymentMatch.Different))
                {
                    throw new ObjectDisposedException(name, "The MongoDB database is being removed.");
                }

                _handles.Add(database, handle);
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

    sealed class Retiring(Handle handle)
    {
        public Handle Handle { get; } = handle;

        public Task? Cleanup { get; set; }
    }

    sealed record Handle(IMongoClient Client, string? ScopeKey, string Seeds, string Name);

    sealed class Removal(Handle handle)
    {
        public Handle Handle { get; } = handle;

        public IMongoClient Client => Handle.Client;

        public string Name => Handle.Name;

        public List<MongoDatabaseRelease> Releases { get; } = [];

        public List<Task> Drains { get; } = [];

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Gets whether the removal retries a drop whose earlier outcome is unknown.
        /// </summary>
        public bool Resumed { get; private init; }

        /// <summary>
        /// Gets or sets whether the drop failed after it may have been applied. Written before the removal settles and
        /// read under the connections' gate.
        /// </summary>
        public bool DropOutcomeUnknown { get; set; }

        /// <summary>
        /// Starts a retry at the drop of a removal whose drop outcome is unknown; its handles are closed and drained.
        /// </summary>
        /// <param name="unknown">The removal whose drop outcome is unknown.</param>
        /// <param name="handle">The handle the retry came through, whose client performs the drop.</param>
        /// <returns>The resumed removal.</returns>
        public static Removal ResumingDropOf(Removal unknown, Handle handle)
        {
            var resumed = new Removal(handle) { Resumed = true };
            resumed.Releases.AddRange(unknown.Releases);
            return resumed;
        }
    }
}
