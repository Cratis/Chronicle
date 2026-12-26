// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

public partial class Sink
{
    static string SessionTimeZoneName(ReadModelDbContext context)
    {
        // Npgsql keeps the session's time zone up to date from what the server reports, so no query is needed.
        context.Database.OpenConnection();
        try
        {
            return ((NpgsqlConnection)context.Database.GetDbConnection()).PostgresParameters["TimeZone"];
        }
        finally
        {
            context.Database.CloseConnection();
        }
    }

    static bool StoresKeyAsInstant(ReadModelDbContext context, string columnName)
    {
        // Do not cache this: a replay started by an old silo may replace the table with the legacy type.
        var schema = context.Entries.EntityType.GetSchema() ?? context.Model.GetDefaultSchema();
        var table = context.GetService<ISqlGenerationHelper>().DelimitIdentifier(context.TableName, schema);
        context.Database.OpenConnection();
        try
        {
            using var command = context.Database.GetDbConnection().CreateCommand();
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = """
                SELECT atttypid = 'pg_catalog.timestamptz'::regtype
                FROM pg_catalog.pg_attribute
                WHERE attrelid = pg_catalog.to_regclass(@table) AND attname = @column AND NOT attisdropped
                """;
            command.AddName("table", table);
            command.AddName("column", columnName);
            return command.ExecuteScalar() is true;
        }
        finally
        {
            context.Database.CloseConnection();
        }
    }

    /// <summary>
    /// Refuse a key that would be ambiguous in a legacy timestamp column.
    /// </summary>
    /// <param name="context">The context the key is used on.</param>
    /// <param name="keyColumn">The key column of the read model.</param>
    /// <param name="key">The key, as it is given to the database.</param>
    /// <exception cref="DateTimeKeyInRepeatedHour">The key falls in a repeated hour.</exception>
    /// <exception cref="DateTimeKeyInUnknownTimeZone">The session time zone cannot be resolved.</exception>
    void CheckRepeatedHour(ReadModelDbContext context, ProjectedColumn keyColumn, DateTime key)
    {
        if (context.Database.GetDatabaseType() != DatabaseType.PostgreSql)
        {
            return;
        }

        var name = SessionTimeZoneName(context);
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone))
        {
            if (!StoresKeyAsInstant(context, keyColumn.Name))
            {
                throw new DateTimeKeyInUnknownTimeZone(_readModelIdentifier, name);
            }
        }
        else if (zone.IsAmbiguousTime(TimeZoneInfo.ConvertTimeFromUtc(key, zone)) && !StoresKeyAsInstant(context, keyColumn.Name))
        {
            throw new DateTimeKeyInRepeatedHour(_readModelIdentifier, zone.Id);
        }
    }

    /// <summary>
    /// Refuse a key before a write that sends other statements first, such as a claim or the joins of the same cycle.
    /// </summary>
    /// <param name="context">The context the key is used on.</param>
    /// <param name="id">The text of the key.</param>
    void EnsureKeyCanBeUsed(ReadModelDbContext context, string id) => _ = BuildIdPredicate(context, id);
}
