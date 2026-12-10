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
/// <param name="clientFactory">The factory for permanent clients.</param>
public class MongoDBClientManager(IMongoDBClientFactory clientFactory) : IMongoDBClientManager
{
    static readonly string[] _authenticationModes = ["none", "scram", "oidc", "x509", "other"];

    readonly Lock _gate = new();
    readonly Dictionary<MongoDBClientIdentity, Entry> _clients = [];
    readonly Dictionary<IMongoClient, Entry> _byClient = new(ReferenceEqualityComparer.Instance);
    readonly MongoDBAuthenticationFailureListeners _listeners = new();
    readonly MongoDBCommandTelemetry? _telemetry;
    readonly IMongoDBOwnedClientFactory? _ownedFactory = clientFactory as IMongoDBOwnedClientFactory;
    readonly ILogger<MongoDBClientManager> _logger = NullLogger<MongoDBClientManager>.Instance;

    /// <summary>Initializes a manager with an owned client factory, optional command telemetry and logging.</summary>
    /// <param name="clientFactory">The factory for permanent clients.</param>
    /// <param name="ownedFactory">The factory for clients that can be retired.</param>
    /// <param name="telemetry">The optional subscriber.</param>
    /// <param name="logger">The optional authentication failure listener logger.</param>
    internal MongoDBClientManager(
        IMongoDBClientFactory clientFactory,
        IMongoDBOwnedClientFactory? ownedFactory,
        MongoDBCommandTelemetry? telemetry = null,
        ILogger<MongoDBClientManager>? logger = null)
        : this(clientFactory)
    {
        _ownedFactory = ownedFactory ?? _ownedFactory;
        _telemetry = telemetry;
        _logger = logger ?? _logger;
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
    /// Notifies all scopes sharing a client when a connection fails to open.
    /// </summary>
    /// <param name="identity">The identity of the client.</param>
    /// <param name="event">The connection opening failure.</param>
    internal void NotifyFailure(MongoDBClientIdentity identity, ConnectionOpeningFailedEvent @event)
    {
        foreach (var listener in _listeners.For(identity))
        {
            try
            {
                listener.OnConnectionOpeningFailed(@event);
            }
            catch (Exception)
            {
                _logger.AuthenticationFailureListenerFailed();
            }
        }
    }

    IMongoClient GetOrOpen(MongoClientSettings settings, bool permanent)
    {
        var identity = MongoDBClientIdentity.From(settings);
        if (settings.ClusterConfigurator?.Target is MongoDBAuthenticationFailureListener listener)
        {
            _listeners.Register(identity, listener);
        }

        Entry entry;
        lock (_gate)
        {
            if (!_clients.TryGetValue(identity, out entry!))
            {
                entry = new(identity, new(() => Open(settings, identity, permanent)));
                _clients.Add(identity, entry);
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

    IMongoClient Open(MongoClientSettings settings, MongoDBClientIdentity identity, bool permanent)
    {
        var configured = settings.Clone();
        var configureCluster = configured.ClusterConfigurator;
        if (configureCluster?.Target is MongoDBAuthenticationFailureListener)
        {
            // The client must not hold the listener alive or subscribe it alongside shared dispatch.
            configureCluster = null;
        }

        configured.ClusterConfigurator = builder =>
        {
            configureCluster?.Invoke(builder);
            builder.Subscribe<ConnectionOpeningFailedEvent>(@event => NotifyFailure(identity, @event));
        };

        var prepared = MongoDBClientSettingsPreparation.Prepare(configured, MongoDBClientSettingsPreparation.KernelStorage, _telemetry);
        if (permanent)
        {
            return clientFactory.Create(prepared);
        }

        var factory = _ownedFactory ?? throw new InvalidOperationException("Acquiring a MongoDB client requires an owned client factory.");
        return factory.CreateOwned(prepared);
    }

    bool ReleaseReference(Entry entry)
    {
        if (entry.Permanent || --entry.References != 0)
        {
            return false;
        }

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

    sealed class Entry(MongoDBClientIdentity key, Lazy<IMongoClient> client)
    {
        public MongoDBClientIdentity Key { get; } = key;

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
