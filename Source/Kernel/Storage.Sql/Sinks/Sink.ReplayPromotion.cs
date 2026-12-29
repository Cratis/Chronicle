// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Observe;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Branches;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

#pragma warning disable SA1202 // Private helpers grouped next to the methods they back.
#pragma warning disable SA1204 // Static helpers grouped next to the methods they back.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The part of <see cref="Sink"/> that promotes a rebuilt replay table to the primary table.
/// </content>
public partial class Sink
{
    enum ReplayTableState
    {
        Available = 0,
        Completed = 1,
        Missing = 2
    }

    async Task<ReplayTableState> GetReplayTableState(ReplayContext context, string replayTable)
    {
        if (replayTable == ReplayContainerNames.ReplayFor(_tableName))
        {
            return ReplayTableState.Available;
        }

        // Check on the primary: opening the replay table could recreate it after the swap committed.
        await using var scope = await OpenScope(_tableName, ConnectionPurpose.Schema);
        await scope.DbContext.EnsureReplayPromotions();
        var tableExists = await TableMigrator<ReadModelDbContext>.TableExists(scope.DbContext, replayTable);
        var marker = PromotionMarker(context.RevertContainerName.Value);
        if (await SwapHasCommitted(scope.DbContext, marker, JobCompletionMarker(context, replayTable)))
        {
            return ReplayTableState.Completed;
        }

        return tableExists ? ReplayTableState.Available : ReplayTableState.Missing;
    }

    ReplayPromotion PromotionMarker(string revertName, string? backupTableName = null) =>
        new(ReplayPromotion.IdentifierFor(_tableName, revertName), _tableName, revertName, backupTableName);

    ReplayPromotion? JobCompletionMarker(ReplayContext context, string replayName) =>
        context.ReplayJobId is Guid jobId && replayName != ReplayContainerNames.ReplayFor(_tableName)
            ? ReplayPromotion.JobCompletionFor(_tableName, jobId)
            : null;

    async Task PerformRenameSwap(ReplayContext context, ReadModelDefinition[] registered, bool alreadyCompleted = false)
    {
        var replayName = await ReplayTableName();
        var jobCompletion = JobCompletionMarker(context, replayName);

        // For a shortened replay job, open only the primary. Another silo may have just
        // removed the shadow in the swap; opening it here would recreate it before our check.
        var openReplay = !alreadyCompleted && jobCompletion is null;
        await using var scope = await OpenScope(openReplay ? replayName : _tableName, ConnectionPurpose.Schema);
        await scope.DbContext.EnsureReplayPromotions();
        var replayHasRows = openReplay && await scope.DbContext.Entries.AsNoTracking().AnyAsync();
        var databaseType = scope.DbContext.Database.GetDatabaseType();
        var revertName = context.RevertContainerName.Value;
        var physicalRevert = ReplayTableNames.ForBackup(databaseType, revertName);

        // Where an earlier release put a backup of the same logical name. It differs only for a shortened name.
        var truncatedRevert = PrimaryKeyNames.TableIdentifier(databaseType, revertName);
        var reachesOwnTable = ReachesOwnTable(databaseType, replayName, truncatedRevert);
        var reachesAnotherTable = ReachesAnotherTable(revertName, truncatedRevert, registered);
        var reachesReadModelTable = reachesOwnTable || reachesAnotherTable;
        var claim = TableClaimFor(databaseType, truncatedRevert, reachesReadModelTable);
        if (alreadyCompleted && claim is null)
        {
            return;
        }

        var marker = PromotionMarker(revertName, physicalRevert);
        var promotion = new ReplayTablePromotion(replayName, revertName, physicalRevert, truncatedRevert, databaseType, replayHasRows, marker, reachesReadModelTable);
        var recoveryName = $"chronicle_replay_backup_{Guid.NewGuid():N}";
        var preservedLegacyBackup = false;

        await RunPromotionTransaction(
            scope.DbContext,
            claim,
            () => alreadyCompleted ? Task.FromResult(true) : SwapHasCommitted(scope.DbContext, marker, jobCompletion),
            async () =>
            {
                preservedLegacyBackup = false;
                preservedLegacyBackup = await PromoteAndRecordCompletion(scope, promotion, recoveryName, jobCompletion);
            });

        if (preservedLegacyBackup)
        {
            _logger.PreservedLegacyReplayBackup(_eventStoreName.Value, _namespace.Value, _tableName, truncatedRevert, recoveryName);
        }
    }

    bool ReachesOwnTable(DatabaseType databaseType, string replayName, string table) =>
        table == PrimaryKeyNames.TableIdentifier(databaseType, _tableName)
            || table == PrimaryKeyNames.TableIdentifier(databaseType, replayName);

    bool ReachesAnotherTable(string revertName, string truncatedRevert, ReadModelDefinition[] registered) =>
        truncatedRevert != revertName && ReplayTableNames.PhysicalOwnerOf(_tableName, truncatedRevert, registered) is not null;

    static ReplayPromotion? TableClaimFor(DatabaseType databaseType, string table, bool reachesReadModelTable) =>
        databaseType == DatabaseType.PostgreSql && reachesReadModelTable ? ReplayPromotion.TableClaimFor(table) : null;

    Task RunPromotionTransaction(ReadModelDbContext context, ReplayPromotion? claim, Func<Task<bool>> completed, Func<Task> promote) =>
        // Publish both renames and their constraint names without exposing a missing primary.
        DatabaseSchemaLock.Run(
            context,
            () => context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(
                async () =>
                {
                    // Rollback retention also truncates revert names for empty replays and second silos.
                    if (claim is not null)
                    {
                        await RecordTableClaim(context, claim);
                    }

                    // Recheck on retry, even if a late writer recreated the replay table.
                    if (!await completed())
                    {
                        await promote();
                    }
                },
                async () => await completed() && (claim is null || await context.ReplayPromotions.AnyAsync(row => row.Id == claim.Id && row.BackupTableName == claim.BackupTableName))),
            _telemetry);

    async Task<bool> PromoteAndRecordCompletion(DbContextScope<ReadModelDbContext> scope, ReplayTablePromotion promotion, string recoveryName, ReplayPromotion? jobCompletion)
    {
        if (jobCompletion is null)
        {
            return await PromoteReplayTable(scope, promotion, recoveryName);
        }

        var hasRows = await JobReplayTableHasRows(scope.DbContext, promotion.ReplayName);
        var preservedLegacyBackup = await PromoteReplayTable(scope, promotion with { ReplayHasRows = hasRows }, recoveryName);
        await RecordJobCompletion(scope.DbContext, jobCompletion);
        return preservedLegacyBackup;
    }

    async Task<bool> JobReplayTableHasRows(ReadModelDbContext context, string replayName)
    {
        if (!await TableExists(context.Database, DatabaseType.PostgreSql, TableSuffixes.Name(context, replayName)))
        {
            throw new ReplayTableIsMissing(_tableName, replayName);
        }

        return await ReplayTableHasRows(context, replayName);
    }

    static Task<bool> ReplayTableHasRows(ReadModelDbContext context, string replayName)
    {
        if (context.TableName == replayName)
        {
            return context.Entries.AsNoTracking().AnyAsync();
        }

        var sqlHelper = context.GetService<ISqlGenerationHelper>();
        var table = sqlHelper.DelimitIdentifier(TableSuffixes.Name(context, replayName));
#pragma warning disable EF1002 // The table identifier is delimited by ISqlGenerationHelper.
        return context.Database.SqlQueryRaw<int>($"SELECT 1 AS \"Value\" FROM {table}").AnyAsync();
#pragma warning restore EF1002
    }

    /// <summary>
    /// Renames the replay table into place inside the promotion transaction.
    /// </summary>
    /// <param name="scope">The <see cref="DbContextScope{TContext}"/> holding the promotion transaction.</param>
    /// <param name="promotion">The <see cref="ReplayTablePromotion"/> describing the tables involved.</param>
    /// <param name="recoveryName">The name a markerless legacy backup is preserved under.</param>
    /// <returns>True when a markerless legacy backup was preserved under the recovery name.</returns>
    /// <exception cref="ReplayTableBecameEmpty">The rebuilt table lost its rows before the promotion.</exception>
    /// <exception cref="UnverifiedReplayBackup">An existing backup cannot be distinguished from a legacy half-swap.</exception>
    async Task<bool> PromoteReplayTable(DbContextScope<ReadModelDbContext> scope, ReplayTablePromotion promotion, string recoveryName)
    {
        var (replayName, _, physicalRevert, truncatedRevert, databaseType, replayHasRows, marker, _) = promotion;
        if (!replayHasRows)
        {
            // No backup is touched on this path, so its ownership cannot block an empty replay.
            var hasPositions = await HasAppliedPositionsTable(scope.DbContext);
            await ExecuteDdl(scope, BuildDropSql(scope, replayName));
            if (hasPositions)
            {
                await RootJoinPositionsFor(scope.DbContext, replayName).ExecuteDeleteAsync();
                await PositionsOf(scope.DbContext, replayName).Clear();
            }

            if (replayName != ReplayContainerNames.ReplayFor(_tableName))
            {
                await RecordPromotion(scope.DbContext, marker with { BackupTableName = null });
            }

            return false;
        }

        // Re-check on every attempt before touching the backup. A reader can recreate an empty
        // replay table after a committed swap; it must never replace the rebuilt primary.
        if (!await ReplayTableHasRows(scope.DbContext, replayName))
        {
            throw new ReplayTableBecameEmpty(replayName);
        }

        // Never move or replace the live or replay table because of identifier truncation.
        var namesCollide = physicalRevert == PrimaryKeyNames.TableIdentifier(databaseType, _tableName)
            || physicalRevert == PrimaryKeyNames.TableIdentifier(databaseType, replayName);
        if (namesCollide)
        {
            throw new UnverifiedReplayBackup(_tableName, physicalRevert);
        }

        var preservedLegacyBackup = await PreserveLegacyBackup(scope, promotion, recoveryName);

        // The old backup is absent, safely preserved, or owned by an earlier identified replay. A shortened name belongs
        // to this replay alone, so there is nothing to drop under it.
        if (physicalRevert == truncatedRevert)
        {
            await ExecuteDdl(scope, BuildDropSql(scope, physicalRevert));
        }

        await ExecuteDdl(scope, BuildRenameSql(scope, databaseType, _tableName, physicalRevert));
        await ExecuteDdl(scope, BuildRenameSql(scope, databaseType, replayName, _tableName));

        // Constraint names must move in the same transaction, before the next replay is created.
        await PrimaryKeyConstraints.NameAfterTable(scope, physicalRevert);
        await PrimaryKeyConstraints.NameAfterTable(scope, _tableName);
        await ReadModelIndexes.NameAfterTable(scope.DbContext, physicalRevert);
        await ReadModelIndexes.NameAfterTable(scope.DbContext, _tableName);
        await PromoteAppliedPositions(scope.DbContext, replayName, physicalRevert);
        await RecordPromotion(scope.DbContext, marker);
        await SignalPromotion(scope);
        return preservedLegacyBackup;
    }

    /// <summary>
    /// Tells live queries that listen for changes that the table was swapped.
    /// </summary>
    /// <param name="scope">The scope the swap runs in.</param>
    /// <remarks>
    /// The promoted table is new, so it gets the change trigger, and the rename itself fires no trigger, so the swap is signalled
    /// explicitly. Both happen in the promotion transaction, which sends the signal when it commits.
    /// </remarks>
    async Task SignalPromotion(DbContextScope<ReadModelDbContext> scope)
    {
        var context = scope.DbContext;
        if (_database.LiveQueryPush is null || context.Database.GetDatabaseType() != DatabaseType.PostgreSql)
        {
            return;
        }

        var schema = context.Entries.EntityType.GetSchema() ?? context.Model.GetDefaultSchema();
        var connection = context.Database.GetDbConnection();
        var transaction = context.Database.CurrentTransaction?.GetDbTransaction();
        await PostgreSqlChangeSignal.EnsureTrigger(connection, schema, _tableName, transaction);
        await PostgreSqlChangeSignal.Notify(connection, schema, _tableName, transaction);
    }

    async Task<bool> PreserveLegacyBackup(DbContextScope<ReadModelDbContext> scope, ReplayTablePromotion promotion, string recoveryName)
    {
        var database = scope.DbContext.Database;
        var (_, _, physicalRevert, truncatedRevert, databaseType, _, _, legacyNameReachesReadModelTable) = promotion;

        // A name can truncate to a live or replay table, which is no backup to rescue.
        if (legacyNameReachesReadModelTable)
        {
            return false;
        }

        if (!await TableExists(database, databaseType, truncatedRevert) ||
            await scope.DbContext.ReplayPromotions.AnyAsync(entry => entry.BackupTableName == truncatedRevert && entry.ContainerName == _tableName))
        {
            return false;
        }

        // Another read model's recorded backup stays where it is when the new backup cannot take its name.
        if (physicalRevert != truncatedRevert && await scope.DbContext.ReplayPromotions.AnyAsync(entry => entry.BackupTableName == truncatedRevert))
        {
            return false;
        }

        // On upgrade a truncated name can collide with an old, markerless backup. Its
        // identity is unknowable, so preserve it, never drop it or invent a completion marker.
        // Exact-name half-swaps and tables owned by another read model still need recovery.
        if (await IsUnverifiableBackup(scope, promotion))
        {
            throw new UnverifiedReplayBackup(_tableName, truncatedRevert);
        }

        await ExecuteDdl(scope, BuildRenameSql(scope, databaseType, truncatedRevert, recoveryName));
        await PrimaryKeyConstraints.NameAfterTable(scope, recoveryName);
        return true;
    }

    async Task<bool> IsUnverifiableBackup(DbContextScope<ReadModelDbContext> scope, ReplayTablePromotion promotion)
    {
        var (_, revertName, _, truncatedRevert, databaseType, _, _, _) = promotion;
        if (truncatedRevert == revertName || !await TableExists(scope.DbContext.Database, databaseType, _tableName))
        {
            return true;
        }

        return await scope.DbContext.ReplayPromotions.AnyAsync(entry =>
            entry.BackupTableName == truncatedRevert || entry.RevertContainerName == revertName);
    }

    static Task<bool> SwapHasCommitted(ReadModelDbContext context, ReplayPromotion marker, ReplayPromotion? jobCompletion)
    {
        var jobMarkerId = jobCompletion?.Id;
        return context.ReplayPromotions.AnyAsync(promotion => promotion.ContainerName == marker.ContainerName
            && ((promotion.Id == marker.Id && promotion.RevertContainerName == marker.RevertContainerName)
                || (jobMarkerId != null && promotion.Id == jobMarkerId)));
    }

    static async Task RecordJobCompletion(ReadModelDbContext context, ReplayPromotion jobCompletion)
    {
        // Backup retention still removes only revert-keyed rows. A newer job supersedes the
        // previous completion marker without forgetting any of the backups that remain.
        await context.ReplayPromotions.Where(promotion => promotion.ContainerName == jobCompletion.ContainerName
            && promotion.RevertContainerName.StartsWith(ReplayPromotion.JobCompletionPrefix) && promotion.Id != jobCompletion.Id)
            .ExecuteDeleteAsync();
        await RecordPromotion(context, jobCompletion);
    }

    static async Task RecordTableClaim(ReadModelDbContext context, ReplayPromotion claim)
    {
        await context.ReplayPromotions.Where(row => row.BackupTableName == claim.BackupTableName && row.Id != claim.Id)
            .ExecuteUpdateAsync(properties => properties.SetProperty(row => row.BackupTableName, (string?)null));
        var updated = await context.ReplayPromotions.Where(row => row.Id == claim.Id)
            .ExecuteUpdateAsync(properties => properties.SetProperty(row => row.BackupTableName, claim.BackupTableName));
        if (updated == 0)
        {
            await InsertPromotion(context, claim);
        }
    }

    static async Task RecordPromotion(ReadModelDbContext context, ReplayPromotion marker)
    {
        // Retain older completion rows until their logical backups are pruned, but transfer ownership
        // of a colliding physical table. Pruning the old name must not drop the newly created backup.
        if (marker.BackupTableName is not null)
        {
            await context.ReplayPromotions.Where(promotion => promotion.BackupTableName == marker.BackupTableName
                && promotion.RevertContainerName != ReplayPromotion.TableClaimPrefix)
                .ExecuteUpdateAsync(properties => properties.SetProperty(promotion => promotion.BackupTableName, (string?)null));
        }

        await InsertPromotion(context, marker);
    }

    static async Task InsertPromotion(ReadModelDbContext context, ReplayPromotion marker)
    {
        context.ReplayPromotions.Add(marker);
        try
        {
            // The marker INSERT shares the DDL transaction. Neither can survive a rollback alone.
            await context.SaveChangesAsync();
        }
        finally
        {
            // A rolled-back attempt must insert again rather than retain EF's accepted/tracked state.
            context.Entry(marker).State = EntityState.Detached;
        }
    }

    static Task<bool> TableExists(DatabaseFacade database, DatabaseType databaseType, string table)
    {
        var name = PrimaryKeyNames.TableIdentifier(databaseType, table);
        var query = databaseType switch
        {
            DatabaseType.PostgreSql => database.SqlQuery<int>($"SELECT 1 AS \"Value\" FROM pg_tables WHERE schemaname = current_schema() AND tablename = {name}"),
            DatabaseType.SqlServer => database.SqlQuery<int>($"SELECT 1 AS [Value] FROM sys.tables WHERE schema_id = SCHEMA_ID() AND name = {name}"),
            _ => database.SqlQuery<int>($"SELECT 1 AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = {name}")
        };
        return query.AnyAsync();
    }

    /// <summary>
    /// Frees the replay table's primary key name before the replay table is created. The primary table of a
    /// database that swapped replays before primary keys followed their tables still holds that name.
    /// </summary>
    async Task NamePrimaryKeyAfterPrimaryTable()
    {
        await using var scope = await OpenScope(_tableName);
        await PrimaryKeyConstraints.NameAfterTable(scope, _tableName);
    }

    static async Task ExecuteDdl(DbContextScope<ReadModelDbContext> scope, string sql)
    {
#pragma warning disable EF1002 // sql is built from delimited identifiers via ISqlGenerationHelper.
        await scope.DbContext.Database.ExecuteSqlRawAsync(sql);
#pragma warning restore EF1002
    }

    static string BuildDropSql(DbContextScope<ReadModelDbContext> scope, string tableName)
    {
        var sqlHelper = scope.DbContext.GetService<ISqlGenerationHelper>();
        return $"DROP TABLE IF EXISTS {sqlHelper.DelimitIdentifier(tableName)}";
    }

    static string BuildRenameSql(DbContextScope<ReadModelDbContext> scope, DatabaseType databaseType, string oldName, string newName)
    {
        if (databaseType == DatabaseType.SqlServer)
        {
            // sp_rename takes name strings, not identifiers. The new name must be the unqualified
            // table name — Microsoft's docs are explicit on this.
            var oldEscaped = oldName.Replace("'", "''", StringComparison.Ordinal);
            var newEscaped = newName.Replace("'", "''", StringComparison.Ordinal);
            return $"EXEC sp_rename N'{oldEscaped}', N'{newEscaped}'";
        }

        var sqlHelper = scope.DbContext.GetService<ISqlGenerationHelper>();
        return $"ALTER TABLE {sqlHelper.DelimitIdentifier(oldName)} RENAME TO {sqlHelper.DelimitIdentifier(newName)}";
    }

    sealed record ReplayTablePromotion(
        string ReplayName,
        string RevertName,
        string PhysicalRevert,
        string TruncatedRevert,
        DatabaseType DatabaseType,
        bool ReplayHasRows,
        ReplayPromotion Marker,
        bool LegacyNameReachesReadModelTable);
}
