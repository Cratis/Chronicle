// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

public partial class EventSequenceMigrator
{
    /// <summary>
    /// The named-tags index on (EventSequenceId, SequenceNumber), covered by the leading keys of the named-tags primary key.
    /// </summary>
    internal const string RedundantTagsIndexName = "IX_cratis_tags_event";

    const string EventSequenceIdColumn = "EventSequenceId";

    /// <summary>
    /// Gets the name of the event source index, covered by the leading key of the parent history index.
    /// </summary>
    /// <param name="tableName">The event sequence table.</param>
    /// <returns>The legacy index name.</returns>
    internal static string RedundantEventSourceIndexName(string tableName) => $"IX_{tableName}_EventSourceId";

    /// <summary>
    /// Drops the legacy indexes that repeat the leading keys of a longer index that is kept: PostgreSQL's event source index
    /// and, on PostgreSQL and SQLite, the named-tags event index. An index is dropped only when its name and its exact
    /// definition match, and when the covering index exists.
    /// </summary>
    /// <param name="context">The already migrated sequence context.</param>
    /// <param name="eventSource">Whether to consider the sequence table's event source index.</param>
    /// <param name="tags">Whether to consider the named-tags event index.</param>
    /// <param name="offline">Whether the caller is the operator-run migration, which waits without a bound. At runtime SQLite
    /// is never touched (dropping a large index holds the single writer lock) and PostgreSQL waits are bounded.</param>
    /// <param name="logger">The optional-index logger.</param>
    /// <param name="cancellationToken">Cancellation of provisioning or application shutdown.</param>
    /// <returns>The names of the legacy indexes that could not be dropped; failures are logged, never thrown.</returns>
    internal static async Task<IReadOnlyList<string>> DropRedundantPrefixIndexes(EventSequenceDbContext context, bool eventSource, bool tags, bool offline, ILogger<EventSequenceMigrator> logger, CancellationToken cancellationToken)
    {
        var candidates = new List<PrefixIndex>();
        if (eventSource && context.Database.IsNpgsql())
        {
            candidates.Add(new(context.TableName, RedundantEventSourceIndexName(context.TableName), ["EventSourceId"], ParentHistoryIndexName(context.TableName)));
        }

        if (tags && (context.Database.IsNpgsql() || (offline && context.Database.IsSqlite())))
        {
            candidates.Add(new(NamedTagsTable, RedundantTagsIndexName, [EventSequenceIdColumn, nameof(NamedTagEntry.SequenceNumber)], null));
        }

        var pending = new List<string>();
        if (candidates.Count == 0)
        {
            return pending;
        }

        try
        {
            await context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                foreach (var candidate in candidates)
                {
                    try
                    {
                        var dropped = context.Database.IsNpgsql()
                            ? await DropPostgreSqlPrefixIndex(context, candidate, offline, cancellationToken)
                            : await DropSqlitePrefixIndex(context, candidate, cancellationToken);
                        if (!dropped)
                        {
                            pending.Add(candidate.Index);
                        }
                    }
                    catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                    {
                        logger.RedundantIndexNotDropped(exception, candidate.Table, candidate.Index);
                        pending.Add(candidate.Index);
                    }
                }
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.RedundantIndexNotDropped(exception, context.TableName, string.Join(", ", candidates.Select(candidate => candidate.Index)));
            return [.. candidates.Select(candidate => candidate.Index)];
        }

        return pending;
    }

#pragma warning disable CA2100 // Catalog values are parameters; DDL identifiers are delimited by the provider.
    static async Task<bool> DropPostgreSqlPrefixIndex(EventSequenceDbContext context, PrefixIndex candidate, bool offline, CancellationToken cancellationToken)
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandTimeout = 0;
        command.CommandText = "SELECT current_schema()";
        if (await command.ExecuteScalarAsync(cancellationToken) is not string schema)
        {
            throw new InvalidOperationException("No current schema is available for the redundant index.");
        }

        var found = await ReadPostgreSqlIndex(command, candidate.Table, candidate.Index, cancellationToken);
        if (found is null)
        {
            return true;
        }

        // A same-name index with another definition belongs to the operator. An invalid one with the right definition is
        // the leftover of an interrupted drop; it is obsolete too, and stays pending until it is gone.
        if (found.Unique || found.Primary || found.Constrained || !string.Equals(found.Method, "btree", StringComparison.Ordinal) || found.Partial || found.Expression ||
            found.KeyCount != found.ColumnCount || found.Columns.Count != found.KeyCount || found.Columns.Count != candidate.Keys.Length || !found.Columns.Select(column => column.Name).SequenceEqual(candidate.Keys, StringComparer.Ordinal) ||
            found.Columns.Any(column => column.Options != 0))
        {
            return true;
        }

        var covering = candidate.CoveringIndex is null
            ? await ReadPostgreSqlIndex(command, candidate.Table, null, cancellationToken)
            : await ReadPostgreSqlIndex(command, candidate.Table, candidate.CoveringIndex, cancellationToken);
        if (!IsCovering(covering, found))
        {
            return true;
        }

        if (offline)
        {
            // The operator-run migration waits for old transactions; CONCURRENTLY never blocks the appends using the table.
            command.Parameters.Clear();
            command.CommandText = DropStatement(sql, found.Name, schema);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }

        // At runtime the wait is bounded, on a dedicated unpooled session so it never holds a connection of the append pool.
        var current = (NpgsqlConnection)context.Database.GetDbConnection();
        var settings = new NpgsqlConnectionStringBuilder(current.ConnectionString) { Pooling = false };
        settings.ApplicationName = $"{(string.IsNullOrEmpty(settings.ApplicationName) ? "chronicle" : settings.ApplicationName)}-chronicle-maintenance";
        await using var maintenance = await current.CloneWithAsync(settings.ConnectionString, cancellationToken);
        await maintenance.OpenAsync(cancellationToken);
        await using var drop = maintenance.CreateCommand();
        drop.CommandText = "SET lock_timeout = '10s'; SET statement_timeout = '120s'";
        await drop.ExecuteNonQueryAsync(cancellationToken);
        drop.CommandText = DropStatement(sql, found.Name, schema);
        await drop.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }

    static string DropStatement(ISqlGenerationHelper sql, string index, string schema) =>
        $"DROP INDEX CONCURRENTLY IF EXISTS {sql.DelimitIdentifier(index, schema)}";

    static bool IsCovering(PostgreSqlIndex? covering, PostgreSqlIndex candidate) =>
        covering is { Valid: true, Ready: true, Live: true, Partial: false, Expression: false } &&
        string.Equals(covering.Method, "btree", StringComparison.Ordinal) &&
        covering.Columns.Count == covering.KeyCount && covering.KeyCount > candidate.KeyCount &&
        covering.Columns.Take(candidate.KeyCount).SequenceEqual(candidate.Columns);

    static async Task<PostgreSqlIndex?> ReadPostgreSqlIndex(DbCommand command, string table, string? index, CancellationToken cancellationToken)
    {
        // One typed row per key position, so no catalog value is ever concatenated or parsed.
        command.Parameters.Clear();
        command.CommandText = "SELECT ix.relname, i.indisvalid, i.indisready, i.indislive, i.indisunique, i.indisprimary, am.amname," +
            " i.indpred IS NOT NULL, i.indexprs IS NOT NULL, i.indnkeyatts::int, i.indnatts::int," +
            " EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = i.indexrelid)," +
            " k.ord::int, a.attname::text, i.indcollation[k.ord - 1]::int8, COALESCE(coll.collname::text, ''), i.indclass[k.ord - 1]::int8, COALESCE(opc.opcname::text, ''), i.indoption[k.ord - 1]::int" +
            " FROM pg_index i JOIN pg_class ix ON ix.oid = i.indexrelid JOIN pg_class t ON t.oid = i.indrelid JOIN pg_namespace n ON n.oid = t.relnamespace JOIN pg_am am ON am.oid = ix.relam" +
            " CROSS JOIN LATERAL unnest(i.indkey::int2[]) WITH ORDINALITY AS k(attnum, ord)" +
            " LEFT JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.attnum" +
            " LEFT JOIN pg_collation coll ON coll.oid = i.indcollation[k.ord - 1]" +
            " LEFT JOIN pg_opclass opc ON opc.oid = i.indclass[k.ord - 1]" +
            " WHERE n.nspname = current_schema() AND t.relname = CAST(@table AS name) AND t.relkind = 'r' AND k.ord <= i.indnkeyatts" +
            (index is null ? " AND i.indisprimary" : " AND ix.relname = CAST(@index AS name)") +
            " ORDER BY k.ord";
        command.AddName("table", table);
        if (index is not null)
        {
            command.AddName("index", index);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var columns = new List<PostgreSqlColumn>();
        PostgreSqlIndex? result = null;
        while (await reader.ReadAsync(cancellationToken))
        {
            result ??= new PostgreSqlIndex(
                reader.GetString(0),
                reader.GetBoolean(1),
                reader.GetBoolean(2),
                reader.GetBoolean(3),
                reader.GetBoolean(4),
                reader.GetBoolean(5),
                reader.GetString(6),
                reader.GetBoolean(7),
                reader.GetBoolean(8),
                reader.GetInt32(9),
                reader.GetInt32(10),
                reader.GetBoolean(11),
                columns);
            columns.Add(new PostgreSqlColumn(
                reader.GetInt32(12),
                await reader.IsDBNullAsync(13, cancellationToken) ? string.Empty : reader.GetString(13),
                reader.GetInt64(14),
                reader.GetString(15),
                reader.GetInt64(16),
                reader.GetString(17),
                reader.GetInt32(18)));
        }

        return result;
    }

    static async Task<bool> DropSqlitePrefixIndex(EventSequenceDbContext context, PrefixIndex candidate, CancellationToken cancellationToken)
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        var connection = context.Database.GetDbConnection();

        // Check and drop under one writer lock, always in the main schema: a same-name TEMP index is not the one to drop.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandTimeout = 0;

        command.CommandText = "SELECT COUNT(*) FROM main.sqlite_master WHERE type = 'index' AND name = @index AND tbl_name = @table";
        command.AddName("index", candidate.Index);
        command.AddName("table", candidate.Table);
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 0)
        {
            return true;
        }

        // A plain index created by CREATE INDEX: not unique, not partial.
        command.CommandText = "SELECT COUNT(*) FROM pragma_index_list(@table, 'main') WHERE name = @index AND \"unique\" = 0 AND partial = 0 AND origin = 'c'";
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 0)
        {
            return true;
        }

        var keys = await ReadSqliteKeys(command, candidate.Index, cancellationToken);
        if (!keys.Select(key => key.Name).SequenceEqual(candidate.Keys, StringComparer.Ordinal) || keys.Any(key => key.Descending))
        {
            return true;
        }

        command.CommandText = "SELECT name FROM pragma_index_list(@table, 'main') WHERE origin = 'pk' AND partial = 0 AND \"unique\" = 1";
        if (await command.ExecuteScalarAsync(cancellationToken) is not string primaryKey)
        {
            return true;
        }

        var cover = await ReadSqliteKeys(command, primaryKey, cancellationToken);
        if (cover.Length <= keys.Length || !cover.Take(keys.Length).SequenceEqual(keys))
        {
            return true;
        }

        // Releasing the pages of a large index holds the single writer lock beyond the busy timeout; only the
        // operator-run migration reaches this point.
        command.CommandText = $"DROP INDEX main.{sql.DelimitIdentifier(candidate.Index)}";
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    static async Task<SqliteKey[]> ReadSqliteKeys(DbCommand command, string index, CancellationToken cancellationToken)
    {
        command.Parameters["@index"].Value = index;
        command.CommandText = "SELECT COALESCE(name, '<expression>'), \"desc\", coll FROM pragma_index_xinfo(@index, 'main') WHERE key = 1 ORDER BY seqno";
        var keys = new List<SqliteKey>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                keys.Add(new(reader.GetString(0), reader.GetInt32(1) != 0, reader.GetString(2)));
            }
        }

        return [.. keys];
    }
#pragma warning restore CA2100

    sealed record PrefixIndex(string Table, string Index, string[] Keys, string? CoveringIndex);

    sealed record SqliteKey(string Name, bool Descending, string Collation);

    sealed record PostgreSqlColumn(int Ordinal, string Name, long Collation, string CollationName, long OperatorClass, string OperatorClassName, int Options);

    sealed record PostgreSqlIndex(string Name, bool Valid, bool Ready, bool Live, bool Unique, bool Primary, string Method, bool Partial, bool Expression, int KeyCount, int ColumnCount, bool Constrained, IReadOnlyList<PostgreSqlColumn> Columns);
}
