// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

/// <summary>
/// Defines a service for migrating read model tables in a SQL database.
/// </summary>
public interface IReadModelMigrator
{
    /// <summary>
    /// Ensures that the table has been created for the given read model container.
    /// </summary>
    /// <param name="tableName">The name of the table to ensure exists.</param>
    /// <param name="context">The <see cref="ReadModelDbContext"/> instance.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task EnsureTableMigrated(string tableName, ReadModelDbContext context);

    /// <summary>
    /// Looks at an existing table without changing anything: never creates the table, adds a column or builds an index.
    /// </summary>
    /// <param name="tableName">The name of the table to look at.</param>
    /// <param name="context">The <see cref="ReadModelDbContext"/> instance, which is not changed.</param>
    /// <returns>True only if the table exists with every column the context expects; false otherwise. Nothing was changed either way.</returns>
    Task<bool> ProbeExistingTable(string tableName, ReadModelDbContext context);

    /// <summary>
    /// Ensures the Chronicle-owned replay promotion marker table exists in the read-model database.
    /// </summary>
    /// <param name="context">The context whose connection is used for the promotion transaction.</param>
    /// <returns>Awaitable task.</returns>
    Task EnsureReplayPromotions(ReadModelDbContext context);

    /// <summary>
    /// Ensures the Chronicle-owned sink cycle receipt table exists in the read-model database.
    /// </summary>
    /// <param name="context">The context whose connection is used to create the table.</param>
    /// <returns>Awaitable task.</returns>
    Task EnsureSinkCycleReceipts(ReadModelDbContext context);

    /// <summary>
    /// Creates the shared table of applied positions when it is missing, or in Verify only checks that it exists.
    /// </summary>
    /// <param name="context">The context to create it through.</param>
    /// <returns>Awaitable task.</returns>
    Task EnsureSinkAppliedPositions(ReadModelDbContext context);

    /// <summary>
    /// Ensures that a claimed write can use its optional column, without changing Verify-mode tables.
    /// </summary>
    /// <param name="context">The schema context for the read model table.</param>
    /// <returns>Whether the optional column can be used.</returns>
    Task<bool> EnsureSinkClaims(ReadModelDbContext context) => Task.FromResult(false);

    /// <summary>
    /// Clears cached migration state for all tables whose connection string starts with the given prefix.
    /// </summary>
    /// <param name="connectionStringPrefix">
    /// Connection string prefix to match. Pass an empty string to clear all cached entries.
    /// </param>
    void ClearMigrationCache(string connectionStringPrefix);
}
