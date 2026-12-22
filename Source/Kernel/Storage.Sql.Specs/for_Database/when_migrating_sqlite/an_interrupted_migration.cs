// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public abstract class an_interrupted_migration : a_cluster_database
{
    protected Exception? _migrationFailure;
    string? _lockAfterInterruption;
    (bool RetriedLock, Exception? Failure) _restart;
    string[] _pending = [];

    protected abstract DbCommandInterceptor InterruptMigration(CancellationTokenSource cancellation);

    async Task Establish()
    {
        using var cancellation = new CancellationTokenSource();
        _migrationFailure = await ObserveMigration(MigrateCluster(_database, cancellation.Token, InterruptMigration(cancellation)), cancellation);

        // Inspect the file after the first context has closed, before a later migration can change the lock.
        using var deadline = new CancellationTokenSource(Deadline);
        _lockAfterInterruption = await ReadLockTimestamp(deadline.Token);
    }

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var lockRetry = new CancelAfterLockRetry(cancellation);
        var failure = await ObserveMigration(MigrateCluster(CreateDatabase(), cancellation.Token, lockRetry), cancellation);
        _restart = (lockRetry.RetriedLock, failure);
        _pending = await PendingClusterMigrations();
    }

    [Fact] public void should_release_its_migration_lock() => _lockAfterInterruption.ShouldBeNull();
    [Fact] public void should_let_the_next_start_migrate_without_waiting_for_its_lock() => _restart.ShouldEqual((false, null));
    [Fact] public void should_apply_remaining_migrations_on_the_next_start() => _pending.ShouldBeEmpty();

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
