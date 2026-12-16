// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

internal static partial class EventStoreNamespaceDatabaseLogging
{
    static readonly object _reported = new();
    static readonly ConditionalWeakTable<IMongoClient, object> _reportedEventDataConsistency = new();

    /// <summary>
    /// Logs the policy decisions for explicitly configured settings once per client.
    /// </summary>
    /// <param name="logger">The logger for the namespace database.</param>
    /// <param name="client">The native MongoDB client, shared across the namespace handles.</param>
    /// <param name="effective">The event data consistency settings.</param>
    internal static void ReportEventDataConsistency(this ILogger logger, IMongoClient client, MongoCollectionSettings effective)
    {
        if (_reportedEventDataConsistency.TryGetValue(client, out _) || !logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        if (!_reportedEventDataConsistency.TryAdd(client, _reported))
        {
            return;
        }

        var configured = client.Settings;
        string?[] changes =
        [
            DescribeReadPreference(configured.ReadPreference.ReadPreferenceMode),
            DescribeReadConcern(configured.ReadConcern.Level, effective.ReadConcern.Level),
            DescribeWriteConcern(configured.WriteConcern.W, effective.WriteConcern.W)
        ];
        var settings = string.Join("; ", changes.OfType<string>());
        if (settings.Length > 0)
        {
            logger.EventDataConsistencyApplied(settings);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Could not ensure the optional correlation ID index for event sequence collection {Collection}; continuing without it")]
    internal static partial void CorrelationIndexUnavailable(this ILogger logger, Exception exception, string collection);

    [LoggerMessage(LogLevel.Warning, "Could not create the legacy index {Index} for event sequence collection {Collection}; continuing without it")]
    internal static partial void LegacyEventIndexUnavailable(this ILogger logger, Exception exception, string collection, string index);

    [LoggerMessage(LogLevel.Warning, "MongoDB event data consistency: {Settings}")]
    static partial void EventDataConsistencyApplied(this ILogger logger, string settings);

    static string? DescribeReadPreference(ReadPreferenceMode configured) => configured == ReadPreferenceMode.Primary
        ? null
        : $"upgraded read preference from {configured} to Primary";

    static string? DescribeReadConcern(ReadConcernLevel? configured, ReadConcernLevel? effective) => configured switch
    {
        null or ReadConcernLevel.Majority => null,
        _ when configured == effective => $"kept the configured {configured} read concern on collections; batch and effect-receipt transactions use Majority",
        _ => $"upgraded read concern from {configured} to {effective}"
    };

    static string? DescribeWriteConcern(WriteConcern.WValue? configured, WriteConcern.WValue? effective) => configured switch
    {
        WriteConcern.WCount count when !count.Equals(effective) => $"upgraded write concern from w={count.Value} to majority",
        WriteConcern.WCount count => $"kept the configured write concern w={count.Value}",
        WriteConcern.WMode mode when !mode.Equals(WriteConcern.WMode.Majority) => "kept the configured tag-set write concern",
        _ => null
    };
}
