// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_another_process_took_the_lock_after_a_failure : a_cluster_database
{
    const string ReplacementTimestamp = "2026-01-01T00:00:00.0000000+00:00";
    readonly Exception _historyReadFailure = new InvalidOperationException();
    Exception? _failure;
    string? _remainingTimestamp;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var failHistoryRead = new FailHistoryRead(_historyReadFailure);
        var replaceLock = new ReplaceLockAfterClosing(_connectionString, () => failHistoryRead.HasFailed, cancellation.Token);
        _failure = await ObserveMigration(MigrateCluster(_database, cancellation.Token, failHistoryRead, replaceLock), cancellation);
        using var deadline = new CancellationTokenSource(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    [Fact] void should_propagate_the_original_failure() => _failure.ShouldEqual(_historyReadFailure);
    [Fact] void should_leave_the_replacement_lock_alone() => _remainingTimestamp.ShouldEqual(ReplacementTimestamp);

    sealed class FailHistoryRead(Exception failure) : DbCommandInterceptor
    {
        public bool HasFailed { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.Transaction is not null && command.CommandText.Contains("FROM \"__EFMigrationsHistory\"", StringComparison.Ordinal))
            {
                HasFailed = true;
                throw failure;
            }

            return new(result);
        }
    }

    sealed class ReplaceLockAfterClosing(string connectionString, Func<bool> hasFailed, CancellationToken cancellationToken) : DbConnectionInterceptor
    {
        bool _replaced;

        public override async Task ConnectionClosedAsync(DbConnection connection, ConnectionEndEventData eventData)
        {
            if (_replaced || !hasFailed())
            {
                return;
            }

            _replaced = true;

            // Simulate clearing the lock manually and a different process taking it before the original owner can release it.
            await using var other = new SqliteConnection(connectionString);
            await other.OpenAsync(cancellationToken);
            await using var command = other.CreateCommand();
            command.CommandText = """DELETE FROM "__EFMigrationsLock" WHERE "Id" = 1;""" +
                """INSERT INTO "__EFMigrationsLock" ("Id", "Timestamp") VALUES (1, $timestamp);""";
            command.Parameters.AddWithValue("$timestamp", ReplacementTimestamp);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
