// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_a_stopped_process_left_the_lock : a_migration_blocked_by_another_process
{
    string? _remainingTimestamp;
    Exception? _failure;

    async Task Because()
    {
        BoundedSqliteHistoryRepository.WaitLimitOverride.Value = TimeSpan.FromMilliseconds(750);
        using var stopIfStillWaiting = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var migration = Catch.Exception(async () =>
        {
            await using var scope = await CreateDatabase().OpenClusterScope(null, stopIfStillWaiting.Token);
        });
        _failure = await migration.WaitAsync(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(stopIfStillWaiting.Token).WaitAsync(Deadline);
    }

    [Fact] void should_find_the_abandoned_lock() => _abandonedTimestamp.ShouldNotBeNull();
    [Fact] void should_fail_startup_with_a_schema_lock_timeout() => _failure.ShouldBeOfExactType<DatabaseSchemaLockNotAcquired>();
    [Fact] void should_preserve_the_timeout_outcome() => ((DatabaseSchemaLockNotAcquired)_failure!).Outcome.ShouldEqual(DatabaseSchemaLockOutcome.Timeout);
    [Fact] void should_leave_the_abandoned_lock_untouched() => _remainingTimestamp.ShouldEqual(_abandonedTimestamp);
    [Fact] void should_identify_the_database_file() => _failure!.Message.ShouldContain(Path.Combine(_directory, "cluster.db"));
    [Fact] void should_not_expose_the_connection_string() => _failure!.Message.ShouldNotContain(_connectionString);
    [Fact] void should_include_the_recovery_command() => _failure!.Message.ShouldContain("""DELETE FROM "__EFMigrationsLock";""");
}
