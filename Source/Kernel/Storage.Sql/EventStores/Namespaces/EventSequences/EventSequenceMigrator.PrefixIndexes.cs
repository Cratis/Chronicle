// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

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
    /// <param name="logger">The optional-index logger.</param>
    /// <param name="cancellationToken">Cancellation of provisioning or application shutdown.</param>
    /// <returns>The names of the legacy indexes that could not be dropped; failures are logged, never thrown.</returns>
    internal static async Task<IReadOnlyList<string>> DropRedundantPrefixIndexes(EventSequenceDbContext context, bool eventSource, bool tags, ILogger<EventSequenceMigrator> logger, CancellationToken cancellationToken)
    {
        var candidates = new List<PrefixIndex>();
        if (eventSource && context.Database.IsNpgsql())
        {
            candidates.Add(new(context.TableName, RedundantEventSourceIndexName(context.TableName), ["EventSourceId"], ParentHistoryIndexName(context.TableName)));
        }

        if (tags && (context.Database.IsNpgsql() || context.Database.IsSqlite()))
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
                            ? await DropPostgreSqlPrefixIndex(context, candidate, cancellationToken)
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
    static async Task<bool> DropPostgreSqlPrefixIndex(EventSequenceDbContext context, PrefixIndex candidate, CancellationToken cancellationToken)
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandTimeout = 0;
        command.CommandText = "SELECT current_schema()";
        if (await command.ExecuteScalarAsync(cancellationToken) is not string schema)
        {
            throw new InvalidOperationException("No current schema is available for the redundant index.");
        }

        var found = await ReadPostgreSqlIndexKeys(command, candidate.Table, candidate.Index, primaryKey: false, cancellationToken);
        if (found is null)
        {
            return true;
        }

        // A same-name index with another definition, or without its covering index, belongs to the operator.
        if (!found.Value.Keys.SequenceEqual(candidate.Keys, StringComparer.Ordinal))
        {
            return true;
        }

        var covering = candidate.CoveringIndex is null
            ? await ReadPostgreSqlIndexKeys(command, candidate.Table, null, primaryKey: true, cancellationToken)
            : await ReadPostgreSqlIndexKeys(command, candidate.Table, candidate.CoveringIndex, primaryKey: false, cancellationToken);
        if (covering?.Keys.Take(candidate.Keys.Length).SequenceEqual(candidate.Keys, StringComparer.Ordinal) != true)
        {
            return true;
        }

        // CONCURRENTLY cannot run in a transaction, and never blocks the appends that use the table.
        command.Parameters.Clear();
        command.CommandText = $"DROP INDEX CONCURRENTLY IF EXISTS {sql.DelimitIdentifier(found.Value.Name, schema)}";
        await command.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }

    static async Task<(string Name, string[] Keys)?> ReadPostgreSqlIndexKeys(DbCommand command, string table, string? index, bool primaryKey, CancellationToken cancellationToken)
    {
        // Only a plain, valid btree on plain ascending columns counts; the name only establishes ownership.
        command.Parameters.Clear();
        command.CommandText = "SELECT ix.relname, string_agg(a.attname, ',' ORDER BY k.ord) FROM pg_index i" +
            " JOIN pg_class ix ON ix.oid = i.indexrelid" +
            " JOIN pg_class t ON t.oid = i.indrelid" +
            " JOIN pg_namespace n ON n.oid = t.relnamespace" +
            " JOIN pg_am am ON am.oid = ix.relam AND am.amname = 'btree'" +
            " CROSS JOIN LATERAL unnest(i.indkey::int2[]) WITH ORDINALITY AS k(attnum, ord)" +
            " JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.attnum" +
            " WHERE n.nspname = current_schema() AND t.relname = CAST(@table AS name) AND t.relkind = 'r'" +
            " AND i.indisvalid AND i.indisready AND i.indislive AND i.indpred IS NULL AND i.indexprs IS NULL" +
            " AND i.indnkeyatts = i.indnatts AND 0 = ALL (i.indoption::int2[])" +
            (primaryKey
                ? " AND i.indisprimary"
                : " AND ix.relname = CAST(@index AS name) AND NOT i.indisprimary AND NOT i.indisunique AND NOT i.indisexclusion" +
                  " AND NOT EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = i.indexrelid)") +
            " GROUP BY ix.relname";
        command.AddName("table", table);
        if (!primaryKey)
        {
            command.AddName("index", index!);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return (reader.GetString(0), reader.GetString(1).Split(','));
    }

    static async Task<bool> DropSqlitePrefixIndex(EventSequenceDbContext context, PrefixIndex candidate, CancellationToken cancellationToken)
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        await using var command = context.Database.GetDbConnection().CreateCommand();

        // Plain (non-unique, non-partial) index created by CREATE INDEX, on exactly the two plain columns.
        command.CommandText = "SELECT (SELECT group_concat(COALESCE(name, '<expression>'), ',') FROM (SELECT name FROM pragma_index_info(@index) ORDER BY seqno))" +
            " FROM pragma_index_list(@table) WHERE name = @index AND \"unique\" = 0 AND partial = 0 AND origin = 'c'";
        command.AddName("table", candidate.Table);
        command.AddName("index", candidate.Index);
        if (await command.ExecuteScalarAsync(cancellationToken) is not string keys || keys != string.Join(',', candidate.Keys))
        {
            return true;
        }

        command.Parameters.Clear();
        command.CommandText = "SELECT group_concat(name, ',') FROM (SELECT name FROM pragma_table_info(@table) WHERE pk > 0 ORDER BY pk)";
        command.AddName("table", candidate.Table);
        var prefix = string.Join(',', candidate.Keys);
        if (await command.ExecuteScalarAsync(cancellationToken) is not string primaryKey || !(primaryKey + ",").StartsWith(prefix + ",", StringComparison.Ordinal))
        {
            return true;
        }

        command.Parameters.Clear();
        command.CommandText = $"DROP INDEX IF EXISTS {sql.DelimitIdentifier(candidate.Index)}";
        await command.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }
#pragma warning restore CA2100

    sealed record PrefixIndex(string Table, string Index, string[] Keys, string? CoveringIndex);
}
