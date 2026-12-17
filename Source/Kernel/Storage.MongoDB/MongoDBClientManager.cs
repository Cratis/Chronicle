// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Arc.MongoDB;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBClientManager"/>.
/// </summary>
public class MongoDBClientManager : IMongoDBClientManager
{
    static readonly string[] _authenticationModes = ["none", "scram", "oidc", "x509", "other"];

    readonly Lock _gate = new();
    readonly Dictionary<MongoDBClientIdentity, Entry> _clients = [];
    readonly Dictionary<IMongoClient, Entry> _byClient = new(ReferenceEqualityComparer.Instance);
    readonly MongoDBAuthenticationFailureListeners _listeners = new();
    readonly MongoDBCommandTelemetry? _telemetry;
    readonly IMongoDBOwnedClientFactory _ownedFactory;
    readonly ILogger<MongoDBClientManager> _logger;

    /// <summary>Initializes a manager whose factory opens every client.</summary>
    /// <param name="clientFactory">The factory, which must also implement <see cref="IMongoDBOwnedClientFactory"/>.</param>
    /// <exception cref="MongoDBClientFactoryDoesNotCreateOwnedClients">The factory does not implement <see cref="IMongoDBOwnedClientFactory"/>.</exception>
    public MongoDBClientManager(IMongoDBClientFactory clientFactory)
        : this(clientFactory, null)
    {
    }

    /// <summary>Initializes a manager with an owned client factory, optional command telemetry and logging.</summary>
    /// <param name="clientFactory">The fallback factory when it supports owned clients.</param>
    /// <param name="ownedFactory">The uncached factory for all clients.</param>
    /// <param name="telemetry">The optional subscriber.</param>
    /// <param name="logger">The optional authentication failure listener logger.</param>
    internal MongoDBClientManager(
        IMongoDBClientFactory clientFactory,
        IMongoDBOwnedClientFactory? ownedFactory,
        MongoDBCommandTelemetry? telemetry = null,
        ILogger<MongoDBClientManager>? logger = null)
    {
        // Chronicle is the only sharing layer and opens every client, permanent or leased, as an owned client; there is no
        // fallback to the cached Create. A factory that cannot do that is refused here rather than on its first use.
        if (ownedFactory is null)
        {
            ArgumentNullException.ThrowIfNull(clientFactory);
        }

        _ownedFactory = ownedFactory
            ?? clientFactory as IMongoDBOwnedClientFactory
            ?? throw new MongoDBClientFactoryDoesNotCreateOwnedClients(clientFactory.GetType());
        _telemetry = telemetry;
        _logger = logger ?? NullLogger<MongoDBClientManager>.Instance;
        telemetry?.ObserveRetainedClients(ObserveRetainedClients);
    }

    /// <inheritdoc/>
    public IMongoClient GetClientFor(MongoClientSettings settings) => GetOrOpen(settings, permanent: true);

    /// <inheritdoc/>
    public IMongoClient Acquire(MongoClientSettings settings) => GetOrOpen(settings, permanent: false);

    /// <inheritdoc/>
    public void Release(IMongoClient client)
    {
        lock (_gate)
        {
            if (!_byClient.TryGetValue(client, out var entry) || !ReleaseReference(entry))
            {
                return;
            }

            _byClient.Remove(client);
        }

        client.Dispose();
    }

    /// <summary>Creates a client manager with the host's optional telemetry and logging.</summary>
    /// <param name="services">The host services.</param>
    /// <returns>The manager.</returns>
    internal static IMongoDBClientManager Create(IServiceProvider services) => new MongoDBClientManager(
        services.GetRequiredService<IMongoDBClientFactory>(),
        services.GetService<IMongoDBOwnedClientFactory>(),
        MongoDBClientSettingsPreparation.GetTelemetry(services),
        services.GetService<ILogger<MongoDBClientManager>>());

    /// <summary>
    /// Unregisters a scope that has released its last database handle.
    /// </summary>
    /// <param name="listener">The scope's listener.</param>
    internal void Unregister(MongoDBAuthenticationFailureListener listener) => _listeners.Unregister(listener);

    /// <summary>
    /// Gets the connection failure handler installed for a client, so specifications can drive it without a server.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <returns>The client's connection failure handler.</returns>
    internal Action<ConnectionOpeningFailedEvent> FailureHandlerFor(IMongoClient client)
    {
        lock (_gate)
        {
            return _byClient[client].NotifyFailure;
        }
    }

    static void NotifyFailure(
        MongoDBAuthenticationFailureListeners listeners,
        MongoDBAuthenticationFailureListeners.Bucket bucket,
        ILogger logger,
        ConnectionOpeningFailedEvent @event)
    {
        foreach (var listener in listeners.For(bucket))
        {
            try
            {
                listener.OnConnectionOpeningFailed(@event);
            }
            catch (Exception)
            {
                logger.AuthenticationFailureListenerFailed();
            }
        }
    }

    static MongoClientSettings Snapshot(MongoClientSettings settings)
    {
        var configured = settings.Clone();
        if (configured.SslSettings is { } ssl)
        {
            // The driver clones SslSettings but shares its certificate collection with the caller.
            ssl.ClientCertificates = ssl.ClientCertificates;
            ssl.Freeze();
        }

        return configured;
    }

    IMongoClient GetOrOpen(MongoClientSettings settings, bool permanent)
    {
        var configured = Snapshot(settings);
        var identity = MongoDBClientIdentity.From(configured);
        Entry entry;
        lock (_gate)
        {
            if (!_clients.TryGetValue(identity, out entry!))
            {
                entry = CreateEntry(configured, identity);
                _clients.Add(identity, entry);
            }

            if (configured.ClusterConfigurator?.Target is MongoDBAuthenticationFailureListener listener)
            {
                _listeners.Register(entry.Listeners, listener);
            }

            // Even a permanent request must reserve the entry while its Lazy is opening.
            if (!entry.Permanent)
            {
                entry.References++;
            }
        }

        IMongoClient client;
        try
        {
            client = entry.Client.Value;
        }
        catch
        {
            lock (_gate)
            {
                ReleaseReference(entry);
            }

            throw;
        }

        lock (_gate)
        {
            if (permanent)
            {
                entry.Permanent = true;
            }

            _byClient.TryAdd(client, entry);
        }

        return client;
    }

    Entry CreateEntry(MongoClientSettings configured, MongoDBClientIdentity identity)
    {
        var bucket = new MongoDBAuthenticationFailureListeners.Bucket();
        var notifyFailure = CreateFailureHandler(bucket);
        return new(identity, bucket, notifyFailure, new(() => Open(configured, notifyFailure)));
    }

    Action<ConnectionOpeningFailedEvent> CreateFailureHandler(MongoDBAuthenticationFailureListeners.Bucket bucket)
    {
        // Keep this closure separate from the one that captures the client's settings to open it.
        var listeners = _listeners;
        var logger = _logger;
        return @event => NotifyFailure(listeners, bucket, logger, @event);
    }

    IMongoClient Open(MongoClientSettings configured, Action<ConnectionOpeningFailedEvent> notifyFailure)
    {
        var configureCluster = configured.ClusterConfigurator;
        if (configureCluster?.Target is MongoDBAuthenticationFailureListener)
        {
            // The client must not hold the listener alive or subscribe it alongside shared dispatch.
            configureCluster = null;
        }

        configured.ClusterConfigurator = builder =>
        {
            configureCluster?.Invoke(builder);
            builder.Subscribe(notifyFailure);
        };

        var prepared = MongoDBClientSettingsPreparation.Prepare(configured, MongoDBClientSettingsPreparation.KernelStorage, _telemetry);

        // Chronicle is the only sharing layer, including for permanent clients.
        return _ownedFactory.CreateOwned(prepared);
    }

    bool ReleaseReference(Entry entry)
    {
        if (entry.Permanent || --entry.References != 0)
        {
            return false;
        }

        _listeners.Retire(entry.Listeners);
        return _clients.Remove(entry.Key);
    }

    Measurement<long>[] ObserveRetainedClients()
    {
        lock (_gate)
        {
            var counts = _byClient.Values.CountBy(entry => entry.AuthenticationMode).ToDictionary();
            return _authenticationModes.Select(mode => new Measurement<long>(
                counts.GetValueOrDefault(mode),
                new KeyValuePair<string, object?>(MongoDBCommandTelemetry.AuthenticationTag, mode))).ToArray();
        }
    }

    sealed class Entry(
        MongoDBClientIdentity key,
        MongoDBAuthenticationFailureListeners.Bucket listeners,
        Action<ConnectionOpeningFailedEvent> notifyFailure,
        Lazy<IMongoClient> client)
    {
        public MongoDBClientIdentity Key { get; } = key;

        public MongoDBAuthenticationFailureListeners.Bucket Listeners { get; } = listeners;

        public Action<ConnectionOpeningFailedEvent> NotifyFailure { get; } = notifyFailure;

        public Lazy<IMongoClient> Client { get; } = client;

        public string AuthenticationMode { get; } = key.Credential?.Mechanism switch
        {
            null when key.Credential is null => "none",
            null or "SCRAM-SHA-1" or "SCRAM-SHA-256" => "scram",
            "MONGODB-OIDC" => "oidc",
            "MONGODB-X509" => "x509",
            _ => "other"
        };

        public int References { get; set; }

        public bool Permanent { get; set; }
    }
}
