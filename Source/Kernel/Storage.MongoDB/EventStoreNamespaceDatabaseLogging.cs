// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB;

internal static partial class EventStoreNamespaceDatabaseLogging
{
    [LoggerMessage(LogLevel.Warning, "Could not ensure the optional correlation ID index for event sequence collection {Collection}; continuing without it")]
    internal static partial void CorrelationIndexUnavailable(this ILogger logger, Exception exception, string collection);

    [LoggerMessage(LogLevel.Warning, "Could not create the legacy index {Index} for event sequence collection {Collection}; continuing without it")]
    internal static partial void LegacyEventIndexUnavailable(this ILogger logger, Exception exception, string collection, string index);
}
