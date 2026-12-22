// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "EF Core owns the returned lock and disposes it; the field only tracks the row to release after the migration.")]
internal sealed class BoundedSqliteHistoryRepository(HistoryRepositoryDependencies dependencies, IDbContextOptions options) : SqliteHistoryRepository(dependencies)
{
    /// <summary>
    /// Overrides the time spent waiting for the lock in the current asynchronous flow.
    /// </summary>
    internal static readonly AsyncLocal<TimeSpan?> WaitLimitOverride = new();

    /// <summary>
    /// Overrides the clock for lock waits and release retries in the current asynchronous flow.
    /// </summary>
    internal static readonly AsyncLocal<TimeProvider?> ClockOverride = new();

    const int LockCommandTimeoutSeconds = 1;
    static readonly TimeSpan _waitLimit = TimeSpan.FromSeconds(60);
    static readonly TimeSpan _warningDelay = TimeSpan.FromSeconds(5);
    static readonly TimeSpan _retryInterval = TimeSpan.FromSeconds(1);
    static readonly TimeSpan _successfulMigrationReleaseLimit = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _failedMigrationReleaseLimit = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The locks of finished migrations whose cleanup failed; only these are eligible for recovery by another context.
    /// </summary>
    static readonly ConcurrentDictionary<string, string> _unreleasedLocks = new(StringComparer.Ordinal);

    readonly ILogger _logger = options.FindExtension<SchemaModeOptionsExtension>()?.MigrationLogger ?? NullLogger.Instance;
    OwnedLock? _ownedLock;
    bool _releaseAfterMigration;

    SqliteConnection Connection => (SqliteConnection)Dependencies.Connection.DbConnection;

    /// <inheritdoc/>
    public override IMigrationsDatabaseLock AcquireDatabaseLock() =>
        throw new NotSupportedException("SQLite schema migrations must use MigrateAsync.");

    /// <inheritdoc/>
    public override async Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(CancellationToken cancellationToken = default)
    {
        Dependencies.MigrationsLogger.AcquiringMigrationLock();
        var clock = ClockOverride.Value ?? TimeProvider.System;
        var waitLimit = WaitLimitOverride.Value ?? _waitLimit;
        var started = clock.GetTimestamp();
        using var warningCancellation = new CancellationTokenSource();
        var warning = WarnWhileWaiting(Connection.DataSource, clock, warningCancellation.Token);

        try
        {
            await Dependencies.Connection.OpenAsync(cancellationToken);
            try
            {
                return await WithShortCommands(() => WaitForLock(clock, started, waitLimit, cancellationToken));
            }
            finally
            {
                await Dependencies.Connection.CloseAsync();
            }
        }
        finally
        {
            await warningCancellation.CancelAsync();
            await warning;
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
        if (_ownedLock is { } ownedLock)
        {
            await Release(ownedLock, migrationFailed);
        }
    }

    static bool IsWriterBusy(SqliteException exception) => exception.SqliteErrorCode is 5 or 6;

    static Task DelayBeforeRetry(TimeProvider clock, long started, TimeSpan limit, CancellationToken cancellationToken)
    {
        var remaining = limit - clock.GetElapsedTime(started);
        return remaining <= TimeSpan.Zero
            ? Task.CompletedTask
            : Task.Delay(remaining < _retryInterval ? remaining : _retryInterval, clock, cancellationToken);
    }

    async Task<IMigrationsDatabaseLock> WaitForLock(TimeProvider clock, long started, TimeSpan limit, CancellationToken cancellationToken)
    {
        var databaseFile = Connection.DataSource;
        DateTimeOffset? observedTimestamp = null;
        var tableReady = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Clip the last delay to the deadline and still try the insert once when it expires.
            var finalAttempt = clock.GetElapsedTime(started) >= limit;
            bool writerBusy;
            try
            {
                if (!tableReady)
                {
                    await EnsureLockTable(cancellationToken);
                    tableReady = true;
                }

                if (_unreleasedLocks.TryGetValue(databaseFile, out var unreleasedTimestamp))
                {
                    await DeleteLock(unreleasedTimestamp, cancellationToken);
                    _unreleasedLocks.TryRemove(new KeyValuePair<string, string>(databaseFile, unreleasedTimestamp));
                }

                var timestamp = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
                if (await TryInsertLock(timestamp, cancellationToken))
                {
                    _ownedLock = new(this, databaseFile, timestamp);
                    return _ownedLock;
                }

                observedTimestamp = await ReadTimestamp(cancellationToken);
                writerBusy = false;
            }
            catch (SqliteException exception) when (IsWriterBusy(exception))
            {
                writerBusy = true;
            }

            if (finalAttempt)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw LockTimeout(databaseFile, limit, writerBusy, observedTimestamp);
            }

            await DelayBeforeRetry(clock, started, limit, cancellationToken);
        }
    }

    DatabaseSchemaLockNotAcquired LockTimeout(string databaseFile, TimeSpan waitLimit, bool writerBusy, DateTimeOffset? observedTimestamp)
    {
        var observation = observedTimestamp is null ? string.Empty : $" (observed timestamp: {observedTimestamp:O})";
        var reason = writerBusy
            ? $"waited {waitLimit:c}; the SQLite file was busy with another writer"
            : $"waited {waitLimit:c}{observation}. Check that no other kernel or tool is using this SQLite file before clearing the lock. " +
                $"Only then, if the lock was abandoned, run: DELETE FROM \"{LockTableName}\";";
        return new(databaseFile, LockTableName, reason, DatabaseSchemaLockOutcome.Timeout);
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
            [timestamp]);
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

    async Task WarnWhileWaiting(string database, TimeProvider clock, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(_warningDelay, clock, cancellationToken);
            DatabaseLogging.WaitingForSqliteMigrationLock(_logger, LockTableName, database);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    async Task Release(OwnedLock ownedLock, bool migrationFailed)
    {
        if (_ownedLock != ownedLock)
        {
            return;
        }

        var limit = migrationFailed ? _failedMigrationReleaseLimit : _successfulMigrationReleaseLimit;
        try
        {
            await DeleteAfterUnwind(ownedLock, limit).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (_ownedLock == ownedLock && !string.IsNullOrEmpty(ownedLock.DatabaseFile))
            {
                _unreleasedLocks[ownedLock.DatabaseFile] = ownedLock.Timestamp;
            }

            DatabaseLogging.CouldNotReleaseSqliteMigrationLock(_logger, LockTableName, ownedLock.DatabaseFile, exception);
            if (!migrationFailed)
            {
                throw;
            }
        }
    }

    async Task DeleteAfterUnwind(OwnedLock ownedLock, TimeSpan limit)
    {
        if (Dependencies.Connection.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("The SQLite migration transaction is still attached to the connection.");
        }

        // Open directly so the normal connection interceptor's WAL setup and long busy timeout do not run during cleanup.
        var openedHere = Connection.State == ConnectionState.Closed;
        if (openedHere)
        {
            await Connection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
        }

        try
        {
            await WithShortCommands(() => DeleteWithRetry(ownedLock, limit)).ConfigureAwait(false);
        }
        finally
        {
            if (openedHere)
            {
                await Connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    async Task<int> DeleteWithRetry(OwnedLock ownedLock, TimeSpan limit)
    {
        var clock = ClockOverride.Value ?? TimeProvider.System;
        var started = clock.GetTimestamp();
        while (true)
        {
            try
            {
                var deleted = await DeleteLock(ownedLock.Timestamp, CancellationToken.None).ConfigureAwait(false);
                _ownedLock = null; // Zero also means our exact row is no longer present.
                return deleted;
            }
            catch (SqliteException exception) when (IsWriterBusy(exception))
            {
                await DelayBeforeRetry(clock, started, limit, CancellationToken.None).ConfigureAwait(false);
                if (clock.GetElapsedTime(started) >= limit)
                {
                    throw;
                }
            }
        }
    }

    async Task<int> DeleteLock(string timestamp, CancellationToken cancellationToken)
    {
        await using var delete = Connection.CreateCommand();
        delete.CommandTimeout = LockCommandTimeoutSeconds;
        delete.CommandText = """DELETE FROM "__EFMigrationsLock" WHERE "Id" = 1 AND "Timestamp" = $timestamp;""";
        delete.Parameters.AddWithValue("$timestamp", timestamp);
        return await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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

    sealed class OwnedLock(BoundedSqliteHistoryRepository repository, string databaseFile, string timestamp) : IMigrationsDatabaseLock
    {
        public IHistoryRepository HistoryRepository => repository;

        public string DatabaseFile => databaseFile;

        public string Timestamp => timestamp;

        public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

        public async ValueTask DisposeAsync()
        {
            // EF can dispose the lock before rolling back its transaction, or skip disposal on early failures.
            if (!repository._releaseAfterMigration)
            {
                await repository.Release(this, migrationFailed: false).ConfigureAwait(false);
            }
        }
    }
}
#pragma warning restore EF1001
