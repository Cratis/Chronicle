// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions;

/// <summary>
/// Projects summary fields from the existing failed partition columns without returning the state JSON.
/// </summary>
internal static class FailedPartitionSummaryQuery
{
    /// <summary>
    /// Creates a composable projection over the failed partitions table.
    /// </summary>
    /// <param name="context">The namespace database context.</param>
    /// <param name="after">The identifier to seek past, if supplied.</param>
    /// <returns>A query returning only summary fields.</returns>
    internal static IQueryable<Row> From(NamespaceDbContext context, FailedPartitionId? after)
    {
        var entity = context.FailedPartitions.EntityType;
        var store = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var helper = context.GetService<ISqlGenerationHelper>();
        var table = helper.DelimitIdentifier(store.Name, store.Schema);
        string Column(string property) => helper.DelimitIdentifier(entity.FindProperty(property)!.GetColumnName(store)!);
        string Alias(string expression, string name) => $"{expression} AS {helper.DelimitIdentifier(name)}";

        var idColumn = Column(nameof(FailedPartition.Id));
        var (quarantined, attempts, lastOccurred, lastKind) = JsonExpressions(context, Column(nameof(FailedPartition.StateJson)));
        var columns = string.Join(
            ", ",
            Alias(idColumn, nameof(Row.Id)),
            Alias(Column(nameof(FailedPartition.ObserverId)), nameof(Row.ObserverId)),
            Alias(Column(nameof(FailedPartition.Partition)), nameof(Row.Partition)),
            Alias(Column(nameof(FailedPartition.IsResolved)), nameof(Row.IsResolved)),
            Alias(quarantined, nameof(Row.IsQuarantined)),
            Alias(attempts, nameof(Row.AttemptCount)),
            Alias(lastOccurred, nameof(Row.LastOccurred)),
            Alias(lastKind, nameof(Row.LastKind)));

        // Only mapped identifiers and fixed, provider-specific expressions become part of the SQL text.
        var sql = $"SELECT {columns} FROM {table}";
        if (after is null) return context.Database.SqlQueryRaw<Row>(sql);

        // Keep the cursor as a parameter and compare with the same native ordering as ORDER BY.
        var seek = $"{sql} WHERE {idColumn} > {{0}}";
        return context.Database.SqlQueryRaw<Row>(seek, after.Value);
    }

    static (string Quarantined, string Attempts, string LastOccurred, string LastKind) JsonExpressions(NamespaceDbContext context, string state)
    {
        if (context.Database.IsNpgsql())
        {
            var last = $"({state}->'Attempts'->-1)";
            return ($"COALESCE(({state}->>'IsQuarantined')::boolean, false)",
                $"COALESCE(jsonb_array_length(NULLIF({state}->'Attempts', 'null'::jsonb)), 0)",
                $"{last}->>'Occurred'", $"({last}->>'Kind')::integer");
        }

        if (context.Database.IsSqlServer())
        {
            var json = $"NULLIF({state}, '')";
            var attempts = $"OPENJSON(JSON_QUERY({json}, '$.Attempts'))";
            var last = $"(SELECT TOP (1) [value] FROM {attempts} ORDER BY CAST([key] AS int) DESC)";
            return ($"CAST(CASE WHEN JSON_VALUE({json}, '$.IsQuarantined') = 'true' THEN 1 ELSE 0 END AS bit)",
                $"(SELECT COUNT(*) FROM {attempts})",
                $"JSON_VALUE({last}, '$.Occurred')", $"CAST(JSON_VALUE({last}, '$.Kind') AS int)");
        }

        var sqliteJson = $"NULLIF({state}, '')";
        return ($"COALESCE(json_extract({sqliteJson}, '$.IsQuarantined'), 0)",
            $"COALESCE(json_array_length({sqliteJson}, '$.Attempts'), 0)",
            $"json_extract({sqliteJson}, '$.Attempts[#-1].Occurred')", $"json_extract({sqliteJson}, '$.Attempts[#-1].Kind')");
    }

    /// <summary>
    /// The result columns of the provider-native summary projection.
    /// </summary>
    /// <param name="Id">The failed partition identifier.</param>
    /// <param name="ObserverId">The observer identifier.</param>
    /// <param name="Partition">The stored partition key.</param>
    /// <param name="IsResolved">Whether the failure is resolved.</param>
    /// <param name="IsQuarantined">Whether retries are quarantined.</param>
    /// <param name="AttemptCount">The number of attempts in the stored state.</param>
    /// <param name="LastOccurred">The timestamp of the last retained attempt, as stored in JSON.</param>
    /// <param name="LastKind">The numeric failure category of that attempt, if present.</param>
    internal sealed record Row(Guid Id, string ObserverId, string Partition, bool IsResolved, bool IsQuarantined, int AttemptCount, string? LastOccurred, int? LastKind)
    {
        /// <summary>
        /// Converts the projected columns to a summary.
        /// </summary>
        /// <returns>The summary.</returns>
        internal FailedPartitionSummary ToSummary() => new(Id, ObserverId, new Key(Partition, ArrayIndexers.NoIndexers), IsResolved, IsQuarantined, AttemptCount)
        {
            LastAttemptAt = LastOccurred is null ? null : DateTimeOffset.Parse(LastOccurred, CultureInfo.InvariantCulture),
            LastFailureKind = LastKind is { } kind ? (FailureKind)kind : FailureKind.Unknown
        };
    }
}
