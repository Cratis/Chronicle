// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.MongoDB;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBClientManager"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="MongoDBClientManager"/> class.
/// </remarks>
/// <param name="clientFactory"><see cref="IMongoDBClientFactory"/> to use for creating clients.</param>
public class MongoDBClientManager(IMongoDBClientFactory clientFactory) : IMongoDBClientManager
{
    readonly ConcurrentDictionary<(string Servers, MongoCredential? Credential), Lazy<IMongoClient>> _clients = new();
    readonly MongoDBCommandTelemetry? _telemetry;

    /// <summary>Initializes a manager with optional command telemetry.</summary>
    /// <param name="clientFactory">The client factory.</param>
    /// <param name="telemetry">The optional subscriber.</param>
    internal MongoDBClientManager(IMongoDBClientFactory clientFactory, MongoDBCommandTelemetry? telemetry)
        : this(clientFactory) => _telemetry = telemetry;

    /// <inheritdoc/>
    /// <remarks>
    /// Clients are shared per set of servers and credential, so settings that only differ in who they authenticate as
    /// never share a client.
    /// </remarks>
    public IMongoClient GetClientFor(MongoClientSettings settings)
    {
        var identifier = (string.Join('#', settings.Servers.Select(_ => _.ToString()).Order()), settings.Credential);
        return _clients.GetOrAdd(
            identifier,
            static (_, state) => new Lazy<IMongoClient>(
                () => state.Factory.Create(MongoDBClientSettingsPreparation.Prepare(state.Settings, MongoDBClientSettingsPreparation.KernelStorage, state.Telemetry)),
                LazyThreadSafetyMode.ExecutionAndPublication),
            (Factory: clientFactory, Settings: settings, Telemetry: _telemetry)).Value;
    }

    /// <summary>Creates a client manager with the host's optional telemetry.</summary>
    /// <param name="services">The host services.</param>
    /// <returns>The manager.</returns>
    internal static IMongoDBClientManager Create(IServiceProvider services) => new MongoDBClientManager(
        services.GetRequiredService<IMongoDBClientFactory>(), MongoDBClientSettingsPreparation.GetTelemetry(services));
}
