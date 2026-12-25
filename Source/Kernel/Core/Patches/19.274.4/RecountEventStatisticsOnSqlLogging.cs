// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patches;

internal static partial class RecountEventStatisticsOnSqlLogging
{
    [LoggerMessage(LogLevel.Information, "Starting the recount of the event statistics")]
    internal static partial void StartingPatch(this ILogger<RecountEventStatisticsOnSql> logger);

    [LoggerMessage(LogLevel.Information, "Started the recount of the event statistics")]
    internal static partial void PatchCompleted(this ILogger<RecountEventStatisticsOnSql> logger);

    [LoggerMessage(LogLevel.Information, "Not recounting the event statistics: the {StorageType} storage counted them correctly")]
    internal static partial void SkippingStorageThatCountedCorrectly(this ILogger<RecountEventStatisticsOnSql> logger, string storageType);

    [LoggerMessage(LogLevel.Information, "Event store {EventStore} has no statistics observer, so there is nothing to recount")]
    internal static partial void NoStatisticsObserver(this ILogger<RecountEventStatisticsOnSql> logger, EventStoreName eventStore);

    [LoggerMessage(LogLevel.Information, "Namespace {Namespace} of event store {EventStore} never ran the statistics observer, so there is nothing to recount")]
    internal static partial void NoStatisticsObserverState(this ILogger<RecountEventStatisticsOnSql> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Recounting the event statistics of namespace {Namespace} of event store {EventStore}")]
    internal static partial void RecountingEventStatistics(this ILogger<RecountEventStatisticsOnSql> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Error, "Could not recount the event statistics of event store {EventStore}")]
    internal static partial void FailedRecountingEventStore(this ILogger<RecountEventStatisticsOnSql> logger, EventStoreName eventStore, Exception exception);

    [LoggerMessage(LogLevel.Error, "Could not recount the event statistics of namespace {Namespace} of event store {EventStore}")]
    internal static partial void FailedRecountingNamespace(this ILogger<RecountEventStatisticsOnSql> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
