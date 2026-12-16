// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Prepares settings for MongoDB clients created by the kernel.
/// </summary>
internal static class MongoDBClientSettingsPreparation
{
    /// <summary>
    /// The default application name for kernel storage clients.
    /// </summary>
    internal const string KernelStorage = "Cratis.Chronicle.Storage";

    /// <summary>
    /// The default application name for the Orleans provider client.
    /// </summary>
    internal const string OrleansProvider = "Cratis.Chronicle.Orleans";

    /// <summary>
    /// The default application name for named sink clients.
    /// </summary>
    internal const string NamedSink = "Cratis.Chronicle.NamedSink";

    static readonly ConditionalWeakTable<Meter, Lazy<MongoDBCommandTelemetry>> _telemetry = new();

    /// <summary>
    /// Resolves optional MongoDB telemetry on the shared kernel meter.
    /// </summary>
    /// <param name="services">The host services.</param>
    /// <returns>The subscriber, or null when metrics are disabled or the meter is absent.</returns>
    internal static MongoDBCommandTelemetry? GetTelemetry(IServiceProvider services)
    {
        var options = services.GetService<IOptions<ChronicleOptions>>()?.Value;
        if (options?.Telemetry.MongoDBCommandMetrics != true)
        {
            return null;
        }

        var meter = services.GetKeyedService<IMeter<MongoDBCommandTelemetry>>(WellKnown.MeterName)?.ActualMeter;
        return meter is null
            ? null
            : _telemetry.GetValue(meter, meter => new(() => new(
                meter,
                services.GetService<TimeProvider>() ?? TimeProvider.System,
                services.GetService<ILoggerFactory>()?.CreateLogger<MongoDBCommandTelemetry>(),
                options.Telemetry.MongoDBSlowCommandThreshold,
                options.Telemetry.EffectiveMongoDBSlowCommandLogInterval))).Value;
    }

    /// <summary>
    /// Makes a client-specific copy, supplying a default application name only when none is configured.
    /// </summary>
    /// <param name="settings">The original settings.</param>
    /// <param name="defaultApplicationName">The application name to use when one was not configured.</param>
    /// <param name="telemetry">Optional command and pool telemetry for the new client.</param>
    /// <returns>The settings for the new client.</returns>
    internal static MongoClientSettings Prepare(MongoClientSettings settings, string defaultApplicationName, MongoDBCommandTelemetry? telemetry = null)
    {
        var clientSettings = settings.Clone();
        clientSettings.ApplicationName ??= defaultApplicationName;
        if (telemetry is not null)
        {
            var existing = clientSettings.ClusterConfigurator;
            clientSettings.ClusterConfigurator = existing is null ? telemetry.Subscribe : existing + telemetry.Subscribe;
        }

        return clientSettings;
    }
}
