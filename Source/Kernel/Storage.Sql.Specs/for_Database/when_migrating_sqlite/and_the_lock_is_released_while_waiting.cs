// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_the_lock_is_released_while_waiting : a_migration_blocked_by_another_process
{
    readonly ILogger<Database> _logger = Substitute.For<ILogger<Database>>();
    bool _releasedByHolder;
    Exception? _failure;
    string[] _pending = [];
    string? _remainingTimestamp;

    protected override ILogger<Database> MigrationLogger => _logger;

    async Task Because()
    {
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        var clock = new a_manual_time_provider();
        BoundedSqliteHistoryRepository.ClockOverride.Value = clock;
        using var cancellation = new CancellationTokenSource(_migrationDeadline);
        var releaseOnRetry = new OnRejectedLockInsert(2, ReleaseHeldLock);
        var migration = MigrateCluster(_database, cancellation.Token, releaseOnRetry);
        try
        {
            await clock.WaitForTimers(2);
            clock.Advance(TimeSpan.FromSeconds(59));
            await clock.WaitForTimers(3);
            clock.Advance(TimeSpan.FromSeconds(1));
        }
        finally
        {
            _failure = await ObserveMigration(migration, cancellation, _migrationDeadline);
        }

        _pending = await PendingClusterMigrations();
        using var deadline = new CancellationTokenSource(_migrationDeadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    [Fact] void should_wait_until_the_holder_releases_the_lock() => _releasedByHolder.ShouldBeTrue();
    [Fact] void should_log_a_warning_while_waiting() => _logger.ReceivedCalls().Any(call =>
        call.GetArguments() is [LogLevel.Warning, EventId { Name: nameof(DatabaseLogging.WaitingForSqliteMigrationLock) }, ..]).ShouldBeTrue();
    [Fact] void should_continue_startup_with_a_lock_freed_just_before_the_deadline() => _failure.ShouldBeNull();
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
