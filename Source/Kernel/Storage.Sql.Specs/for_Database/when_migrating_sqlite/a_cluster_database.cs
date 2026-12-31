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

public abstract class a_cluster_database : given.a_sqlite_database
{
    protected static readonly TimeSpan _migrationDeadline = TimeSpan.FromSeconds(45);

    protected static bool IsLockInsert(DbCommand command) =>
        command.CommandText.StartsWith("INSERT OR IGNORE INTO \"__EFMigrationsLock\"", StringComparison.Ordinal);

    protected static async Task<Exception?> ObserveMigration(Task migration, CancellationTokenSource cancellation, TimeSpan? deadline = null)
    {
        var bound = deadline ?? Deadline;
        try
        {
            return await Catch.Exception(() => migration.WaitAsync(bound));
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

    protected async Task MigrateCluster(Database database, CancellationToken cancellationToken, params IInterceptor[] interceptors)
    {
        var target = new SqlTarget(_connectionString, string.Empty, null);
        var options = new DbContextOptionsBuilder<ClusterDbContext>(database.BuildOptions<ClusterDbContext>(target))
            .AddInterceptors(interceptors)
            .Options;
        await using var context = new ClusterDbContext(options);
        var migrate = typeof(Database).GetMethod("MigrateWithLock", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)migrate.Invoke(database, [context, target, $"cluster:{_connectionString}", cancellationToken])!;
    }

    protected async Task<string[]> PendingClusterMigrations()
    {
        var target = new SqlTarget(_connectionString, string.Empty, null);
        await using var context = new ClusterDbContext(_database.BuildOptions<ClusterDbContext>(target));
        using var deadline = new CancellationTokenSource(Deadline);
        return (await context.Database.GetPendingMigrationsAsync(deadline.Token)).ToArray();
    }

    protected async Task<string?> ReadLockTimestamp(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """SELECT "Timestamp" FROM "__EFMigrationsLock" WHERE "Id" = 1""";
        return (string?)await command.ExecuteScalarAsync(cancellationToken);
    }
}
