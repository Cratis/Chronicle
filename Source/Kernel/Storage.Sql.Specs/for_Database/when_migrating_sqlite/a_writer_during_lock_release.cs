// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public abstract class a_writer_during_lock_release : a_cluster_database
{
    protected bool _releaseWasBlocked;

    protected async Task<Exception?> MigrateWithReleaseBlocked(bool exhaustReleaseBudget)
    {
        var clock = new a_manual_time_provider();
        BoundedSqliteHistoryRepository.ClockOverride.Value = clock;
        using var cancellation = new CancellationTokenSource(_migrationDeadline);
        await using var writer = new SqliteConnection(_connectionString);
        var committed = new ObserveCommit();
        var startWriter = new StartWriterAfterCommit(writer, committed, cancellation.Token);
        var migration = MigrateCluster(_database, cancellation.Token, committed, startWriter);

        try
        {
            // The first timer is the acquisition warning; the next follows a busy DELETE during release.
            var retryScheduled = clock.WaitForTimers(2);
            if (await Task.WhenAny(retryScheduled, migration) == retryScheduled)
            {
                await retryScheduled;
                _releaseWasBlocked = true;
                if (exhaustReleaseBudget)
                {
                    clock.Advance(TimeSpan.FromSeconds(30));
                }
            }
        }
        finally
        {
            await writer.CloseAsync();
            if (!exhaustReleaseBudget)
            {
                clock.Advance(TimeSpan.FromSeconds(1));
            }
        }

        return await ObserveMigration(migration, cancellation, _migrationDeadline);
    }

    sealed class ObserveCommit : DbTransactionInterceptor
    {
        public bool Committed { get; private set; }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Committed = true;
            return Task.CompletedTask;
        }
    }

    sealed class StartWriterAfterCommit(SqliteConnection writer, ObserveCommit commit, CancellationToken cancellationToken) : DbConnectionInterceptor
    {
        bool _writerStarted;

        public override async Task ConnectionClosedAsync(DbConnection connection, ConnectionEndEventData eventData)
        {
            if (!commit.Committed || _writerStarted)
            {
                return;
            }

            _writerStarted = true;
            await writer.OpenAsync(cancellationToken);
            await using var command = writer.CreateCommand();
            command.CommandText = "BEGIN IMMEDIATE;";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
