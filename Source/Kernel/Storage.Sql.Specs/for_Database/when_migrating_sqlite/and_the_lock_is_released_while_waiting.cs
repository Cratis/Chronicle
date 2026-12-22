// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_the_lock_is_released_while_waiting : a_migration_blocked_by_another_process
{
    bool _releasedByHolder;
    Exception? _failure;
    string[] _pending = [];
    string? _remainingTimestamp;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var releaseOnRetry = new OnRejectedLockInsert(2, ReleaseHeldLock);
        _failure = await ObserveMigration(MigrateCluster(_database, cancellation.Token, releaseOnRetry), cancellation);
        _pending = await PendingClusterMigrations();
        using var deadline = new CancellationTokenSource(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    [Fact] void should_have_waited_for_another_process_to_release_the_lock() => _releasedByHolder.ShouldBeTrue();
    [Fact] void should_continue_startup() => _failure.ShouldBeNull();
    [Fact] void should_apply_the_migrations() => _pending.ShouldBeEmpty();
    [Fact] void should_release_its_own_lock_after_a_successful_migration() => _remainingTimestamp.ShouldBeNull();

    async Task ReleaseHeldLock(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """DELETE FROM "__EFMigrationsLock" WHERE "Id" = 1 AND "Timestamp" = $timestamp;""";
        command.Parameters.AddWithValue("$timestamp", _abandonedTimestamp);
        _releasedByHolder = await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
