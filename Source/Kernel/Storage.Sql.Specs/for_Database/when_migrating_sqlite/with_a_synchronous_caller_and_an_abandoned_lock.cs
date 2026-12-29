// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class with_a_synchronous_caller_and_an_abandoned_lock : a_migration_blocked_by_another_process
{
    Exception? _failure;
    string? _remainingTimestamp;

    async Task Because()
    {
        var clock = new a_manual_time_provider();
        var waitLimit = TimeSpan.FromSeconds(2);
        BoundedSqliteHistoryRepository.ClockOverride.Value = clock;
        BoundedSqliteHistoryRepository.WaitLimitOverride.Value = waitLimit;

        // Like a grain activation, the caller blocks a scheduler that runs one task at a time.
        var migration = Task.Factory.StartNew(
            () =>
            {
                var target = new SqlTarget(_connectionString, string.Empty, null);
                using var context = new ClusterDbContext(_database.BuildOptions<ClusterDbContext>(target));
                return Catch.Exception(() => context.Database.Migrate());
            },
            CancellationToken.None,
            TaskCreationOptions.DenyChildAttach,
            new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);

        // Wait for the warning and retry timers, or surface an immediate migration failure.
        var retry = clock.WaitForTimers(2);
        if (await Task.WhenAny(migration, retry) == retry)
        {
            await retry;
            clock.Advance(waitLimit);
        }

        _failure = await migration.WaitAsync(Deadline, TimeProvider.System);
        using var deadline = new CancellationTokenSource(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    [Fact] void should_propagate_the_schema_lock_failure() => _failure.ShouldBeOfExactType<DatabaseSchemaLockNotAcquired>();
    [Fact] void should_report_the_timeout_outcome() => ((DatabaseSchemaLockNotAcquired)_failure!).Outcome.ShouldEqual(DatabaseSchemaLockOutcome.Timeout);
    [Fact] void should_preserve_the_abandoned_lock() => _remainingTimestamp.ShouldEqual(_abandonedTimestamp);
}
