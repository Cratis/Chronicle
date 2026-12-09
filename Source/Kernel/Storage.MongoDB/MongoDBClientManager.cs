// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Arc.MongoDB;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBClientManager"/>.
/// </summary>
/// <param name="clientFactory">The factory for permanent clients.</param>
public class MongoDBClientManager(IMongoDBClientFactory clientFactory) : IMongoDBClientManager
{
    static readonly string[] _authenticationModes = ["none", "scram", "oidc", "x509", "other"];

    readonly Lock _gate = new();
    readonly Dictionary<ClientKey, Entry> _clients = [];
    readonly Dictionary<IMongoClient, Entry> _byClient = new(ReferenceEqualityComparer.Instance);
    readonly MongoDBCommandTelemetry? _telemetry;
    readonly IMongoDBOwnedClientFactory? _ownedFactory = clientFactory as IMongoDBOwnedClientFactory;

    /// <summary>Initializes a manager with an owned client factory and optional command telemetry.</summary>
    /// <param name="clientFactory">The factory for permanent clients.</param>
    /// <param name="ownedFactory">The factory for clients that can be retired.</param>
    /// <param name="telemetry">The optional subscriber.</param>
    internal MongoDBClientManager(IMongoDBClientFactory clientFactory, IMongoDBOwnedClientFactory? ownedFactory, MongoDBCommandTelemetry? telemetry = null)
        : this(clientFactory)
    {
        _ownedFactory = ownedFactory ?? _ownedFactory;
        _telemetry = telemetry;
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

    /// <summary>Creates a client manager with the host's optional telemetry.</summary>
    /// <param name="services">The host services.</param>
    /// <returns>The manager.</returns>
    internal static IMongoDBClientManager Create(IServiceProvider services) => new MongoDBClientManager(
        services.GetRequiredService<IMongoDBClientFactory>(),
        services.GetService<IMongoDBOwnedClientFactory>(),
        MongoDBClientSettingsPreparation.GetTelemetry(services));

    IMongoClient GetOrOpen(MongoClientSettings settings, bool permanent)
    {
        var key = new ClientKey(string.Join('#', settings.Servers.Select(server => server.ToString()).Order()), settings.Credential);
        Entry entry;
        lock (_gate)
        {
            if (!_clients.TryGetValue(key, out entry!))
            {
                entry = new(key, new(() => Open(settings, permanent)));
                _clients.Add(key, entry);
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

    IMongoClient Open(MongoClientSettings settings, bool permanent)
    {
        var prepared = MongoDBClientSettingsPreparation.Prepare(settings, MongoDBClientSettingsPreparation.KernelStorage, _telemetry);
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

    readonly record struct ClientKey(string Servers, MongoCredential? Credential);

    sealed class Entry(ClientKey key, Lazy<IMongoClient> client)
    {
        public ClientKey Key { get; } = key;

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
