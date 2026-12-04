// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Reflection;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Represents the SQL implementation of <see cref="IReservedEventSequenceIds"/>.
/// </summary>
/// <param name="database">The <see cref="IDatabase"/> used to ask the database how it resolves names.</param>
public class SqlReservedEventSequenceIds(IDatabase database) : IReservedEventSequenceIds
{
    /// <summary>Every name, including the one used in OBJECT_ID, is a parameter; the statements below are built from literals only.</summary>
    /// <remarks>Table names resolve by the catalog collation; shared state and closed stream rows compare by the database collation; the object lookup is a second signal once the table exists. A contained database keeps these apart.</remarks>
    const string SqlServerQuery =
        "SELECT CASE " +
        "WHEN (@id COLLATE CATALOG_DEFAULT = @log COLLATE CATALOG_DEFAULT OR @id COLLATE DATABASE_DEFAULT = @log COLLATE DATABASE_DEFAULT OR (OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) IS NOT NULL AND OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) = OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@log)))) THEN 1 " +
        "WHEN (@id COLLATE CATALOG_DEFAULT = @system COLLATE CATALOG_DEFAULT OR @id COLLATE DATABASE_DEFAULT = @system COLLATE DATABASE_DEFAULT OR (OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) IS NOT NULL AND OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) = OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@system)))) THEN 2 " +
        "WHEN (@id COLLATE CATALOG_DEFAULT = @outbox COLLATE CATALOG_DEFAULT OR @id COLLATE DATABASE_DEFAULT = @outbox COLLATE DATABASE_DEFAULT OR (OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) IS NOT NULL AND OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@id)) = OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME(@outbox)))) THEN 3 " +
        "WHEN (LEFT(@id, LEN(@inbox)) COLLATE CATALOG_DEFAULT = @inbox COLLATE CATALOG_DEFAULT " +
        "OR LEFT(@id, LEN(@inbox)) COLLATE DATABASE_DEFAULT = @inbox COLLATE DATABASE_DEFAULT) " +
        "AND LEFT(@id, LEN(@inbox)) COLLATE Latin1_General_BIN2 <> @inbox COLLATE Latin1_General_BIN2 THEN 4 " +
        "ELSE 0 END";

    const string PostgreSqlQuery =
        "SELECT CASE " +
        "WHEN @id::name = @log::name THEN 1 " +
        "WHEN @id::name = @system::name THEN 2 " +
        "WHEN @id::name = @outbox::name THEN 3 " +
        "WHEN left(@id, 6)::name = @inbox::name AND left(@id, 6) <> @inbox THEN 4 " +
        "ELSE 0 END";

    const string SqliteQuery =
        "SELECT CASE " +
        "WHEN @id = @log COLLATE NOCASE THEN 1 " +
        "WHEN @id = @system COLLATE NOCASE THEN 2 " +
        "WHEN @id = @outbox COLLATE NOCASE THEN 3 " +
        "WHEN substr(@id, 1, 6) = @inbox COLLATE NOCASE AND substr(@id, 1, 6) <> @inbox THEN 4 " +
        "ELSE 0 END";

    /// <summary>Created by EF Core for migrations (see SqlDatabaseCatalog.MigrationHistory).</summary>
    const string MigrationsHistoryTable = "__EFMigrationsHistory";

    /// <summary>Derived per event sequence by UniqueConstraintsStorage ("{eventSequenceId}_{constraint}_constraint").</summary>
    const string ConstraintSuffix = "_constraint";

    /// <summary>Derived per event sequence by UniqueConstraintsStorage ("{eventSequenceId}_{constraint}_constraint_values").</summary>
    const string ConstraintValuesSuffix = "_constraint_values";

    static readonly HashSet<string> _names = new(
        typeof(WellKnownTableNames)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(_ => _.IsLiteral && _.FieldType == typeof(string))
            .Select(_ => (string)_.GetRawConstantValue()!)
            .Append(EventSequenceMigrator.NamedTagsTable)
            .Append(MigrationsHistoryTable),
        StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public bool IsReserved(EventSequenceId eventSequenceId)
    {
        var value = eventSequenceId.Value;
        return _names.Contains(value) ||
            value.EndsWith(ConstraintSuffix, StringComparison.OrdinalIgnoreCase) ||
            value.EndsWith(ConstraintValuesSuffix, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public async Task<EventSequenceId?> WellKnownDestinationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var facade = scope.DbContext.Database;
        var provider = facade switch
        {
            var f when f.IsSqlServer() => ReservedDestinationProvider.SqlServer,
            var f when f.IsNpgsql() => ReservedDestinationProvider.PostgreSql,
            _ => ReservedDestinationProvider.Sqlite
        };
        var connection = facade.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            return await Resolve(connection, provider, eventSequenceId);
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    /// <summary>
    /// Asks the database, on an open connection, which built-in sequence an identifier resolves to.
    /// </summary>
    /// <param name="connection">An open <see cref="DbConnection"/> to the namespace database.</param>
    /// <param name="provider">The <see cref="ReservedDestinationProvider"/> the connection is for.</param>
    /// <param name="eventSequenceId">The identifier to resolve.</param>
    /// <returns>The built-in <see cref="EventSequenceId"/> it resolves to, or null.</returns>
    /// <exception cref="UnexpectedReservedDestinationAnswer">The database answered with something that is not a known code.</exception>
    internal static async Task<EventSequenceId?> Resolve(DbConnection connection, ReservedDestinationProvider provider, EventSequenceId eventSequenceId)
    {
        await using var command = connection.CreateCommand();
        if (provider == ReservedDestinationProvider.SqlServer) command.CommandText = SqlServerQuery;
        else if (provider == ReservedDestinationProvider.PostgreSql) command.CommandText = PostgreSqlQuery;
        else command.CommandText = SqliteQuery;
        AddParameter(command, "id", eventSequenceId.Value);
        AddParameter(command, "log", EventSequenceId.Log.Value);
        AddParameter(command, "system", EventSequenceId.System.Value);
        AddParameter(command, "outbox", EventSequenceId.Outbox.Value);
        AddParameter(command, "inbox", EventSequenceId.InboxPrefix);
        var answer = await command.ExecuteScalarAsync();
        return answer switch
        {
            null or DBNull => throw new UnexpectedReservedDestinationAnswer("no value"),
            int or long or short or byte or decimal => Interpret(Convert.ToInt32(answer)),
            _ => throw new UnexpectedReservedDestinationAnswer($"a value of type {answer.GetType().Name}")
        };
    }

    static EventSequenceId? Interpret(int code) => code switch
    {
        0 => null,
        1 => EventSequenceId.Log,
        2 => EventSequenceId.System,
        3 => EventSequenceId.Outbox,
        4 => EventSequenceId.Inbox,
        _ => throw new UnexpectedReservedDestinationAnswer($"the code {code}")
    };

    static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
