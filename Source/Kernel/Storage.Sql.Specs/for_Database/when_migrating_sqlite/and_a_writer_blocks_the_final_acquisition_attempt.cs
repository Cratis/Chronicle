// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_a_writer_blocks_the_final_acquisition_attempt : a_migration_blocked_by_another_process
{
    Exception? _failure;
    string? _remainingTimestamp;

    async Task Because()
    {
        var clock = new a_manual_time_provider();
        var waitLimit = TimeSpan.FromSeconds(1);
        BoundedSqliteHistoryRepository.ClockOverride.Value = clock;
        BoundedSqliteHistoryRepository.WaitLimitOverride.Value = waitLimit;
        using var cancellation = new CancellationTokenSource(_migrationDeadline);
        await using (var writer = new SqliteConnection(_connectionString))
        {
            var startWriter = new OnRejectedLockInsert(1, async token =>
            {
                await writer.OpenAsync(token);
                await using var command = writer.CreateCommand();
                command.CommandText = "BEGIN IMMEDIATE;";
                await command.ExecuteNonQueryAsync(token);
            });
            var migration = MigrateCluster(_database, cancellation.Token, startWriter);
            try
            {
                await clock.WaitForTimers(2);
                clock.Advance(waitLimit);
            }
            finally
            {
                _failure = await ObserveMigration(migration, cancellation, _migrationDeadline);
            }
        }

        _remainingTimestamp = await ReadLockTimestamp(cancellation.Token);
    }

    [Fact] void should_time_out() => _failure.ShouldBeOfExactType<DatabaseSchemaLockNotAcquired>();
    [Fact] void should_diagnose_a_busy_writer() => _failure!.Message.ShouldContain("another writer");
    [Fact] void should_not_advise_deleting_the_lock() => _failure!.Message.ShouldNotContain("DELETE FROM");
    [Fact] void should_leave_the_other_process_lock_untouched() => _remainingTimestamp.ShouldEqual(_abandonedTimestamp);
}
