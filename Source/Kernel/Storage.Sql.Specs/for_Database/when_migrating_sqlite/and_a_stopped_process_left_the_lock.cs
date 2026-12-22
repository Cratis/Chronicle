// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_a_stopped_process_left_the_lock : given.a_sqlite_database
{
    string? _abandonedTimestamp;
    string? _remainingTimestamp;
    Exception? _failure;

    async Task Establish()
    {
        using var deadline = new CancellationTokenSource(Deadline);
        await using (var previous = Context())
        {
            // A killed process closes its connection without disposing the migration lock.
            _ = await previous.GetService<IHistoryRepository>().AcquireDatabaseLockAsync(deadline.Token);
        }

        _abandonedTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    async Task Because()
    {
        using var stopIfStillWaiting = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var migration = Catch.Exception(async () =>
        {
            await using var scope = await CreateDatabase().OpenClusterScope(null, stopIfStillWaiting.Token);
        });
        _failure = await migration.WaitAsync(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(CancellationToken.None).WaitAsync(Deadline);
    }

    [Fact] void should_find_the_abandoned_lock() => _abandonedTimestamp.ShouldNotBeNull();
    [Fact] void should_fail_startup_with_a_schema_lock_timeout() => _failure.ShouldBeOfExactType<DatabaseSchemaLockNotAcquired>();
    [Fact] void should_leave_the_abandoned_lock_untouched() => _remainingTimestamp.ShouldEqual(_abandonedTimestamp);

    async Task<string?> ReadLockTimestamp(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """SELECT "Timestamp" FROM "__EFMigrationsLock" WHERE "Id" = 1""";
        return (string?)await command.ExecuteScalarAsync(cancellationToken);
    }
}
