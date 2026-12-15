// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Branches;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>The part of <see cref="Database"/> that removes the tables of a branch.</content>
public partial class Database
{
    /// <summary>
    /// Drop the tables of a branch from its origin's event store database.
    /// </summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The namespace addressing the branch.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A branch owns no database, only the tables carrying its suffix, including the history of their
    /// migrations. Dropping them, and forgetting that they were migrated, leaves nothing of the branch behind.
    /// </remarks>
    internal async Task DropScopeTables(EventStoreName store, EventStoreNamespaceName @namespace) =>
        await DropScopeTables(store, @namespace, await CurrentNamespaceIdentity(store, @namespace));

    /// <summary>
    /// Check whether a branch has tables in its origin's event store database.
    /// </summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The namespace addressing the branch.</param>
    /// <returns>True if any of its tables exist.</returns>
    internal async Task<bool> ScopeTablesExist(EventStoreName store, EventStoreNamespaceName @namespace) =>
        await ScopeTablesExist(@namespace, await CurrentNamespaceIdentity(store, @namespace));

    static async Task<IReadOnlyList<string>> ListTables(DbContext context)
    {
        var query = context.Database switch
        {
            var database when database.IsSqlServer() => "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_SCHEMA = SCHEMA_NAME()",
            var database when database.IsNpgsql() => "SELECT table_name FROM information_schema.tables WHERE table_type = 'BASE TABLE' AND table_schema = current_schema()",
            _ => "SELECT name FROM sqlite_master WHERE type = 'table'"
        };

        var connection = context.Database.GetDbConnection();
        await SqlConnectionOpenRetry.Open(connection);
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The statements are built from delimited table names read from the database catalog.")]
    static async Task ExecuteOnConnection(DbContext context, string sql)
    {
        var connection = context.Database.GetDbConnection();
        await SqlConnectionOpenRetry.Open(connection);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    async Task<bool> ScopeTablesExist(EventStoreNamespaceName @namespace, DatabaseIdentity identity)
    {
        var suffix = BranchScope.EventStoreSuffixOf(@namespace);
        var target = await ExistingTarget(identity, ConnectionPurpose.Runtime);
        if (target is null || suffix.IsNone)
        {
            return false;
        }

        await using var context = new DbContext(BuildOptions<DbContext>(target, SchemaMode.Verify));
        return (await ListTables(context)).Any(_ => TableSuffixes.Owns(_, suffix));
    }

    async Task DropScopeTables(EventStoreName store, EventStoreNamespaceName @namespace, DatabaseIdentity identity, Func<Task<bool>>? stillRemoving = null)
    {
        var suffix = BranchScope.EventStoreSuffixOf(@namespace);
        var target = await ExistingTarget(identity, ConnectionPurpose.Schema);
        if (target is null || suffix.IsNone)
        {
            return;
        }

        await using var context = new DbContext(BuildOptions<DbContext>(target));
        var helper = context.GetService<ISqlGenerationHelper>();
        foreach (var table in (await ListTables(context)).Where(_ => TableSuffixes.Owns(_, suffix)))
        {
            if (stillRemoving is not null && !await stillRemoving()) return;
            await ExecuteOnConnection(context, $"DROP TABLE {helper.DelimitIdentifier(table)}");
        }

        ForgetScope(store, @namespace, suffix, target);
    }

    /// <summary>
    /// Forget that the tables of a branch were migrated, so they are created again on its next use.
    /// </summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The namespace addressing the branch.</param>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the branch.</param>
    /// <param name="target">The <see cref="SqlTarget"/> of the namespace's database.</param>
    void ForgetScope(EventStoreName store, EventStoreNamespaceName @namespace, BranchSuffix suffix, SqlTarget target)
    {
        var prefixes = new[] { $"namespace:{store.Value}:{@namespace.Value}:", "jobs:" };
        foreach (var key in _migratedKeys.Keys.Where(_ => _.Key.StartsWith(prefixes[0], StringComparison.Ordinal) ||
            (_.Key.StartsWith(prefixes[1], StringComparison.Ordinal) && _.Key.EndsWith($":{suffix.Value}", StringComparison.Ordinal))))
        {
            _migratedKeys.TryRemove(key, out _);
        }

        foreach (var key in _ensuredTableGenerations.Keys.Where(_ => TableSuffixes.Owns(_.Table, suffix) || _.Table.Contains($":{@namespace.Value}:", StringComparison.Ordinal)))
        {
            _ensuredTableGenerations.TryRemove(key, out _);
        }

        ClearTableMigrationCache(target.ConnectionString);
    }
}
