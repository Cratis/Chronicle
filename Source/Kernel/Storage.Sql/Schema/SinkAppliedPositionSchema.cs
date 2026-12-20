// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.Sql.Schema;

#pragma warning disable EF1002 // The statement is built from constants of this assembly.

/// <summary>
/// The definition, read-only validation and explicit offline provisioning of the table of applied positions.
/// </summary>
/// <remarks>
/// In <see cref="SchemaMode.Verify"/> the runtime only validates and never issues DDL; creating the table is reserved for explicit offline provisioning.
/// </remarks>
internal static class SinkAppliedPositionSchema
{
    const string Table = WellKnownTableNames.SinkAppliedPositions;
    static readonly string[] _columns = ["ReadModelKey", "PartitionKey", "ReadModel", "Partition", "EventSequenceNumber"];

    /// <summary>
    /// Builds the definition of the table.
    /// </summary>
    /// <param name="providerName">The EF provider name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns>The migration builder holding the create operation.</returns>
    internal static MigrationBuilder CreateOperations(string? providerName, string tableName)
    {
        var migrationBuilder = new MigrationBuilder(providerName);
        migrationBuilder.CreateTable(
            name: tableName,
            columns: table => new
            {
                ReadModelKey = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                PartitionKey = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                ReadModel = table.StringColumn(migrationBuilder, nullable: false),
                Partition = table.StringColumn(migrationBuilder, nullable: false),
                EventSequenceNumber = table.Column<long>(nullable: false)
            },
            constraints: table => table.PrimaryKey($"PK_{tableName}", position => new { position.ReadModelKey, position.PartitionKey }));
        return migrationBuilder;
    }

    /// <summary>
    /// Validates that the table exists with its columns, by reading no rows from it.
    /// </summary>
    /// <param name="context">The context to read through, using its connection and current transaction.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SchemaNotCurrent">The table is missing or lacks a column.</exception>
    internal static async Task Validate(DbContext context)
    {
        if (await Exists(context))
        {
            return;
        }

        throw new SchemaNotCurrent(context.Database.GetDbConnection().Database, Table, [$"table '{Table}' is missing or lacks one of its columns ({string.Join(", ", _columns)})"]);
    }

    /// <summary>
    /// Provisions the table inside the schema lock when it does not exist.
    /// </summary>
    /// <param name="context">The offline schema context.</param>
    /// <param name="serviceProvider">The services holding the table migrator.</param>
    /// <returns>Awaitable task.</returns>
    internal static Task Provision(DbContext context, IServiceProvider serviceProvider) =>
        DatabaseSchemaLock.Run(context, async () =>
        {
            if (await Exists(context))
            {
                return;
            }

            var operations = CreateOperations(context.Database.ProviderName, Table);
            await serviceProvider.GetRequiredService<ITableMigrator<DbContext>>().ExecuteMigrationOperations(context, operations);
        });

    static async Task<bool> Exists(DbContext context)
    {
        var quote = context.Database.GetDatabaseType() == DatabaseType.SqlServer ? ("[", "]") : ("\"", "\"");
        string Quoted(string name) => $"{quote.Item1}{name}{quote.Item2}";
        var sql = $"SELECT CAST(COUNT(*) AS bigint) AS \"Value\" FROM (SELECT {string.Join(", ", _columns.Select(Quoted))} FROM {Quoted(Table)} WHERE 1 = 0) AS positions";
        try
        {
            await context.Database.SqlQueryRaw<long>(sql).SingleAsync();
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }
}
