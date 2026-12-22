// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints;

/// <summary>
/// Writes a per-source claim atomically, preserving the sequence number of an unchanged claim.
/// </summary>
internal static class UniqueConstraintSourceUpsert
{
    /// <summary>
    /// Inserts or replaces the claim, using the value index to refuse claims held by other sources.
    /// </summary>
    /// <param name="context">The constraint table context.</param>
    /// <param name="claim">The requested claim.</param>
    /// <param name="cancellationToken">Cancellation of the write.</param>
    /// <returns>The asynchronous operation.</returns>
    internal static Task Write(UniqueConstraintDbContext context, UniqueConstraintIndexEntry claim, CancellationToken cancellationToken) =>
        context.Database.CreateExecutionStrategy().ExecuteAsync(token => Execute(context, claim, token), cancellationToken);

    static async Task Execute(UniqueConstraintDbContext context, UniqueConstraintIndexEntry claim, CancellationToken cancellationToken)
    {
        var entity = context.Entries.EntityType;
        var store = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var helper = context.GetService<ISqlGenerationHelper>();
        var table = EscapeBraces(helper.DelimitIdentifier(store.Name, store.Schema));
        var key = Column(nameof(claim.EventSourceId));
        var value = Column(nameof(claim.Value));
        var sequence = Column(nameof(claim.SequenceNumber));
        var subject = Column(nameof(claim.Subject));
        var columns = $"{key}, {value}, {sequence}, {subject}";
        const string values = "({0}, {1}, {2}, {3})";
        var assignments = $"{sequence} = CASE WHEN target.{value} = {{1}} THEN target.{sequence} ELSE {{2}} END, {value} = {{1}}, {subject} = {{3}}";
        var sql = context.Database.IsSqlServer()
            ? $"MERGE {table} WITH (HOLDLOCK) AS target USING (VALUES ({{0}})) AS source ({key}) " +
              $"ON target.{key} = source.{key} COLLATE {UniqueConstraintOrdinalColumns.SqlServerCollation} " +
              $"WHEN MATCHED THEN UPDATE SET {assignments} WHEN NOT MATCHED THEN INSERT ({columns}) VALUES {values};"
            : $"INSERT INTO {table} AS target ({columns}) VALUES {values} ON CONFLICT ({key}) DO UPDATE SET {assignments};";

        // Bind the EF mappings to preserve each provider's column types, including a null subject.
        await using var command = context.Database.GetDbConnection().CreateCommand();
        object[] parameters =
        [
            Parameter(nameof(claim.EventSourceId), "source", claim.EventSourceId),
            Parameter(nameof(claim.Value), "value", claim.Value),
            Parameter(nameof(claim.SequenceNumber), "sequence", claim.SequenceNumber),
            Parameter(nameof(claim.Subject), "subject", claim.Subject)
        ];
        await context.Database.ExecuteSqlAsync(FormattableStringFactory.Create(sql, parameters), cancellationToken);

        string Column(string property) => EscapeBraces(helper.DelimitIdentifier(entity.FindProperty(property)!.GetColumnName(store)!));

        object Parameter(string property, string name, object? parameterValue) => entity.FindProperty(property)!.GetRelationalTypeMapping()
            .CreateParameter(command, helper.GenerateParameterName(name), parameterValue);
    }

    static string EscapeBraces(string identifier) => identifier.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal);
}
