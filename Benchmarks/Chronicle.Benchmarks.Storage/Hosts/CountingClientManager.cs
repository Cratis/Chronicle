// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Benchmarks.Storage.Hosts;

/// <summary>Creates a MongoDB client whose command monitoring feeds a <see cref="CommandCounter"/>.</summary>
/// <param name="counter">The counter.</param>
/// <param name="telemetry">The production command metrics subscriber, when enabled.</param>
/// <param name="capture">Optional fixture read-command capture, in explain mode only.</param>
internal sealed class CountingClientManager(CommandCounter counter, MongoDBCommandTelemetry? telemetry, Action<CommandStartedEvent>? capture = null) : IMongoDBClientManager, IDisposable
{
    readonly Lock _gate = new();
    MongoClient? _client;

    /// <summary>Gets the client created by <see cref="GetClientFor"/>.</summary>
    /// <exception cref="InvalidOperationException">No client has been created yet.</exception>
    internal IMongoClient Client => _client ?? throw new InvalidOperationException("No MongoDB client has been created.");

    /// <inheritdoc/>
    public IMongoClient GetClientFor(MongoClientSettings settings)
    {
        lock (_gate)
        {
            if (_client is not null)
            {
                return _client;
            }

            var countedSettings = settings.Clone();
            countedSettings.ClusterConfigurator += CountCommands;
            return _client = new MongoClient(MongoDBClientSettingsPreparation.Prepare(countedSettings, MongoDBClientSettingsPreparation.KernelStorage, telemetry));
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _client?.Dispose();

    void CountCommands(ClusterBuilder builder)
    {
        builder.Subscribe<CommandSucceededEvent>(succeeded => counter.Record(succeeded.CommandName))
            .Subscribe<CommandFailedEvent>(failed => counter.Record(failed.CommandName));
        if (capture is not null) builder.Subscribe(capture);
    }
}
