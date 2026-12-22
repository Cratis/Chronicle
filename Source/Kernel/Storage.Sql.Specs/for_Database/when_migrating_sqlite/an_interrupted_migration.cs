// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Reflection;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public abstract class an_interrupted_migration : given.a_sqlite_database
{
    protected Exception? _migrationFailure;
    long _lockRowsAfterInterruption;
    (bool RetriedLock, Exception? Failure) _restart;

    protected static bool IsLockInsert(DbCommand command) =>
        command.CommandText.StartsWith("INSERT OR IGNORE INTO \"__EFMigrationsLock\"", StringComparison.Ordinal);

    protected abstract DbCommandInterceptor InterruptMigration(CancellationTokenSource cancellation);

    async Task Establish()
    {
        using var cancellation = new CancellationTokenSource();
        _migrationFailure = await ObserveMigration(MigrateCluster(_database, InterruptMigration(cancellation), cancellation.Token), cancellation);

        // Inspect the file after the first context has closed, before a later migration can change the lock.
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """SELECT COUNT(*) FROM "__EFMigrationsLock" WHERE "Id" = 1""";
        _lockRowsAfterInterruption = (long)(await command.ExecuteScalarAsync())!;
    }

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var lockRetry = new CancelAfterLockRetry(cancellation);
        var failure = await ObserveMigration(MigrateCluster(CreateDatabase(), lockRetry, cancellation.Token), cancellation);
        _restart = (lockRetry.RetriedLock, failure);
    }

    [Fact] public void should_release_its_migration_lock() => _lockRowsAfterInterruption.ShouldEqual(0L);
    [Fact] public void should_let_the_next_start_migrate_without_waiting_for_its_lock() => _restart.ShouldEqual((false, null));

    async Task MigrateCluster(Database database, DbCommandInterceptor interceptor, CancellationToken cancellationToken)
    {
        var target = new SqlTarget(_connectionString, string.Empty, null);
        var options = new DbContextOptionsBuilder<ClusterDbContext>(database.BuildOptions<ClusterDbContext>(target))
            .AddInterceptors(interceptor)
            .Options;
        await using var context = new ClusterDbContext(options);
        var migrate = typeof(Database).GetMethod("MigrateWithLock", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)migrate.Invoke(database, [context, target, $"cluster:{_connectionString}", cancellationToken])!;
    }

    static async Task<Exception?> ObserveMigration(Task migration, CancellationTokenSource cancellation)
    {
        try
        {
            return await Catch.Exception(() => migration.WaitAsync(Deadline));
        }
        finally
        {
            if (!migration.IsCompleted)
            {
                // A deadline is not a substitute for stopping the wait and closing the context.
                await cancellation.CancelAsync().WaitAsync(Deadline);
                await Catch.Exception(() => migration).WaitAsync(Deadline);
            }
        }
    }

    sealed class CancelAfterLockRetry(CancellationTokenSource cancellation) : DbCommandInterceptor
    {
        int _rejectedAttempts;

        public bool RetriedLock => _rejectedAttempts >= 2;

        public override async ValueTask<object?> ScalarExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            object? result,
            CancellationToken cancellationToken = default)
        {
            // The second zero-row insert establishes that EF actually waited and retried.
            if (IsLockInsert(command) && result is 0L && ++_rejectedAttempts == 2)
            {
                await cancellation.CancelAsync();
            }

            return result;
        }
    }
}
