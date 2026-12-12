// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Log messages for <see cref="EventSequenceMigrator"/>.
/// </summary>
internal static partial class EventSequenceMigratorLogging
{
    [LoggerMessage(LogLevel.Debug, "Creating event sequence table {TableName}")]
    internal static partial void CreatingEventSequenceTable(this ILogger<EventSequenceMigrator> logger, string tableName);

    [LoggerMessage(LogLevel.Information, "Adding Tags column to existing event sequence table {TableName}")]
    internal static partial void AddingTagsColumn(this ILogger<EventSequenceMigrator> logger, string tableName);

    [LoggerMessage(LogLevel.Information, "Adding EventSource column to existing event sequence table {TableName}")]
    internal static partial void AddingEventSourceColumn(this ILogger<EventSequenceMigrator> logger, string tableName);

    [LoggerMessage(LogLevel.Information, "Adding CompensationFor column to existing event sequence table {TableName}")]
    internal static partial void AddingCompensationForColumn(this ILogger<EventSequenceMigrator> logger, string tableName);

    [LoggerMessage(LogLevel.Warning, "Could not ensure the optional correlation ID index for event sequence table {TableName}; continuing without it")]
    internal static partial void CorrelationIndexUnavailable(this ILogger<EventSequenceMigrator> logger, Exception exception, string tableName);

    [LoggerMessage(LogLevel.Warning, "The optional correlation ID index {IndexName} is pending for populated SQLite event sequence table {TableName}; create it with --migrate-only or pre-create it by name")]
    internal static partial void CorrelationIndexPending(this ILogger<EventSequenceMigrator> logger, string tableName, string indexName);

    [LoggerMessage(LogLevel.Warning, "The optional correlation ID index {IndexName} is pending for SQL Server event sequence table {TableName}; it is built when the table is empty or idle, or with --migrate-only")]
    internal static partial void SqlServerCorrelationIndexPending(this ILogger<EventSequenceMigrator> logger, string tableName, string indexName);

    [LoggerMessage(LogLevel.Warning, "Could not drop the redundant index {IndexName} on {TableName}; continuing, it is retried at the next start or with --migrate-only")]
    internal static partial void RedundantIndexNotDropped(this ILogger<EventSequenceMigrator> logger, Exception exception, string tableName, string indexName);
}
