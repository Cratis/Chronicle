// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Globalization;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
#pragma warning disable EF1001 // EF's custom migrations history table docs derive from an internal provider repository and replace IHistoryRepository.
using Microsoft.EntityFrameworkCore.Sqlite.Migrations.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Bounds the wait for SQLite's migration lock and releases only the row this repository inserted.
/// </summary>
/// <param name="dependencies">The EF Core history repository dependencies.</param>
/// <param name="options">The scoped context options.</param>
internal sealed class BoundedSqliteHistoryRepository(HistoryRepositoryDependencies dependencies, IDbContextOptions options) : SqliteHistoryRepository(dependencies)
{
    /// <summary>
    /// Overrides the time spent waiting for the lock in the current asynchronous flow.
    /// </summary>
    internal static readonly AsyncLocal<TimeSpan?> WaitLimitOverride = new();

    const int LockCommandTimeoutSeconds = 1;
    static readonly TimeSpan _waitLimit = TimeSpan.FromSeconds(60);
    static readonly TimeSpan _warningDelay = TimeSpan.FromSeconds(5);
    static readonly TimeSpan _releaseLimit = TimeSpan.FromSeconds(2);

    readonly ILogger _logger = options.FindExtension<SchemaModeOptionsExtension>()?.MigrationLogger ?? NullLogger.Instance;
    string? _ownedTimestamp;
    bool _releaseAfterMigration;

    SqliteConnection Connection => (SqliteConnection)Dependencies.Connection.DbConnection;

    /// <inheritdoc/>
    public override async Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(CancellationToken cancellationToken = default)
    {
        Dependencies.MigrationsLogger.AcquiringMigrationLock();
        var database = Connection.DataSource;
        var waitLimit = WaitLimitOverride.Value ?? _waitLimit;
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(waitLimit);
        using var warningCancellation = new CancellationTokenSource();
        var warning = WarnWhileWaiting(database, warningCancellation.Token);
        DateTimeOffset? observedTimestamp = null;

        try
        {
            await Dependencies.Connection.OpenAsync(wait.Token);
            try
            {
                return await WithShortCommands(TimeLockAcquisition);
            }
            finally
            {
                await Dependencies.Connection.CloseAsync();
            }
        }
        catch (OperationCanceledException) when (wait.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            var observation = observedTimestamp is null ? string.Empty : $" (observed timestamp: {observedTimestamp:O})";
            var reason = $"waited {waitLimit:c}{observation}. Check that no other kernel or tool is using this SQLite file before clearing the lock. " +
                $"Only then, if the lock was abandoned, run: DELETE FROM \"{LockTableName}\";";
            throw new DatabaseSchemaLockNotAcquired(database, LockTableName, reason, DatabaseSchemaLockOutcome.Timeout);
        }
        finally
        {
            await warningCancellation.CancelAsync();
            await warning;
        }

        async Task<IMigrationsDatabaseLock> TimeLockAcquisition()
        {
            var delay = TimeSpan.FromSeconds(1);
            var tableReady = false;
            while (true)
            {
                wait.Token.ThrowIfCancellationRequested();
                try
                {
                    if (!tableReady)
                    {
                        await EnsureLockTable(wait.Token);
                        tableReady = true;
                    }

                    var timestamp = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
                    if (await TryInsertLock(timestamp, wait.Token))
                    {
                        _ownedTimestamp = timestamp;
                        return new OwnedLock(this, timestamp);
                    }

                    observedTimestamp = await ReadTimestamp(wait.Token) ?? observedTimestamp;
                }
                catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
                {
                    // A SQLite writer may also prevent the lock-table commands from running.
                }

                await Task.Delay(delay, wait.Token);
                delay *= 2;
            }
        }
    }

    /// <summary>
    /// Defers EF's disposal of the lock until after the entire migration has unwound.
    /// </summary>
    internal void DeferReleaseUntilMigrationEnds() => _releaseAfterMigration = true;

    /// <summary>
    /// Releases the lock after EF has finished using the connection and closed any migration transaction.
    /// </summary>
    /// <param name="migrationFailed">Whether a migration failure must be preserved.</param>
    /// <returns>A task that completes when the release attempt ends.</returns>
    internal async Task ReleaseAfterMigration(bool migrationFailed)
    {
        _releaseAfterMigration = false;
        if (_ownedTimestamp is { } timestamp)
        {
            await Release(timestamp, migrationFailed);
        }
    }

    async Task EnsureLockTable(CancellationToken cancellationToken)
    {
        var exists = Dependencies.RawSqlCommandBuilder.Build($"SELECT COUNT(*) FROM sqlite_master WHERE name = '{LockTableName}' AND type = 'table';");
        if (await exists.ExecuteScalarAsync(CommandParameters(), cancellationToken) is not 0L)
        {
            return;
        }

        var create = Dependencies.RawSqlCommandBuilder.Build(
            $"""CREATE TABLE IF NOT EXISTS "{LockTableName}" ("Id" INTEGER NOT NULL CONSTRAINT "PK_{LockTableName}" PRIMARY KEY, "Timestamp" TEXT NOT NULL);""");
        await create.ExecuteNonQueryAsync(CommandParameters(), cancellationToken);
    }

    async Task<bool> TryInsertLock(string timestamp, CancellationToken cancellationToken)
    {
        var insert = Dependencies.RawSqlCommandBuilder.Build(
            $$"""INSERT OR IGNORE INTO "{{LockTableName}}" ("Id", "Timestamp") VALUES (1, {0}); SELECT changes();""",
            [new SqliteParameter("$timestamp", timestamp)]);
        return await insert.RelationalCommand.ExecuteScalarAsync(CommandParameters(insert.ParameterValues), cancellationToken) is 1L;
    }

    async Task<DateTimeOffset?> ReadTimestamp(CancellationToken cancellationToken)
    {
        var read = Dependencies.RawSqlCommandBuilder.Build($"""SELECT "Timestamp" FROM "{LockTableName}" WHERE "Id" = 1;""");
        var value = await read.ExecuteScalarAsync(CommandParameters(), cancellationToken);
        return value is string timestamp && DateTimeOffset.TryParse(timestamp, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
    }

    RelationalCommandParameterObject CommandParameters(IReadOnlyDictionary<string, object?>? parameters = null) =>
        new(Dependencies.Connection, parameters, null, Dependencies.CurrentContext.Context, Dependencies.CommandLogger, CommandSource.Migrations);

    async Task WarnWhileWaiting(string database, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(_warningDelay, cancellationToken);
            DatabaseLogging.WaitingForSqliteMigrationLock(_logger, LockTableName, database);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    async Task Release(string timestamp, bool migrationFailed)
    {
        if (_ownedTimestamp != timestamp)
        {
            return;
        }

        _ownedTimestamp = null;
        var database = Connection.DataSource;
        using var deadline = new CancellationTokenSource(_releaseLimit);
        try
        {
            if (Dependencies.Connection.CurrentTransaction is not null)
            {
                throw new InvalidOperationException("The SQLite migration transaction is still attached to the connection.");
            }

            // Open directly so the normal connection interceptor's WAL setup and long busy timeout do not run during cleanup.
            var openedHere = Connection.State == ConnectionState.Closed;
            if (openedHere)
            {
                await Connection.OpenAsync(deadline.Token).ConfigureAwait(false);
            }

            try
            {
                await WithShortCommands(async () =>
                {
                    await using var delete = Connection.CreateCommand();
                    delete.CommandTimeout = LockCommandTimeoutSeconds;
                    delete.CommandText = """DELETE FROM "__EFMigrationsLock" WHERE "Id" = 1 AND "Timestamp" = $timestamp;""";
                    delete.Parameters.AddWithValue("$timestamp", timestamp);
                    return await delete.ExecuteNonQueryAsync(deadline.Token).ConfigureAwait(false);
                }).ConfigureAwait(false);
            }
            finally
            {
                if (openedHere)
                {
                    await Connection.CloseAsync().ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception)
        {
            DatabaseLogging.CouldNotReleaseSqliteMigrationLock(_logger, LockTableName, database, exception);
            if (!migrationFailed)
            {
                throw;
            }
        }
    }

    async Task<T> WithShortCommands<T>(Func<Task<T>> run)
    {
        await using var pragma = Connection.CreateCommand();
        pragma.CommandTimeout = LockCommandTimeoutSeconds;
        pragma.CommandText = "PRAGMA busy_timeout;";
        var busyTimeout = (long)(await pragma.ExecuteScalarAsync().ConfigureAwait(false))!;
        var commandTimeout = Dependencies.Connection.CommandTimeout;

        // Microsoft.Data.Sqlite executes synchronously. Cap its command retries and disable the native busy handler
        // (normally 30 seconds) for these commands so it cannot block past their cancellation budgets.
        pragma.CommandText = "PRAGMA busy_timeout=0;";
        await pragma.ExecuteNonQueryAsync().ConfigureAwait(false);
        Dependencies.Connection.CommandTimeout = LockCommandTimeoutSeconds;
        try
        {
            return await run().ConfigureAwait(false);
        }
        finally
        {
            Dependencies.Connection.CommandTimeout = commandTimeout;
#pragma warning disable CA2100 // SQLite PRAGMA does not accept parameters; this integer was read from SQLite itself.
            pragma.CommandText = string.Create(CultureInfo.InvariantCulture, $"PRAGMA busy_timeout={busyTimeout};");
#pragma warning restore CA2100
            await pragma.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
    }

    sealed class OwnedLock(BoundedSqliteHistoryRepository repository, string timestamp) : IMigrationsDatabaseLock
    {
        public IHistoryRepository HistoryRepository => repository;

        public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

        public async ValueTask DisposeAsync()
        {
            // EF can dispose the lock before rolling back its transaction, or skip disposal on early failures.
            if (!repository._releaseAfterMigration)
            {
                await repository.Release(timestamp, migrationFailed: false).ConfigureAwait(false);
            }
        }
    }
}
#pragma warning restore EF1001
