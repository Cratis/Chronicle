// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_a_new_start_recovers_its_own_unreleased_lock : a_writer_during_lock_release
{
    Exception? _firstFailure;
    Exception? _restartFailure;
    string? _unreleasedTimestamp;
    string? _remainingTimestamp;
    string[] _pending = [];

    async Task Establish()
    {
        _firstFailure = await MigrateWithReleaseBlocked(exhaustReleaseBudget: true);
        using var deadline = new CancellationTokenSource(_migrationDeadline);
        _unreleasedTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource(_migrationDeadline);
        _restartFailure = await ObserveMigration(MigrateCluster(CreateDatabase(), cancellation.Token), cancellation, _migrationDeadline);
        _remainingTimestamp = await ReadLockTimestamp(cancellation.Token);
        _pending = await PendingClusterMigrations();
    }

    [Fact] void should_fail_the_first_start_when_it_cannot_release_its_lock() =>
        (_firstFailure is SqliteException { SqliteErrorCode: 5 or 6 }).ShouldBeTrue();
    [Fact] void should_have_left_the_lock_in_the_file() => _unreleasedTimestamp.ShouldNotBeNull();
    [Fact] void should_allow_another_start_in_the_same_process() => _restartFailure.ShouldBeNull();
    [Fact] void should_leave_the_file_unlocked() => _remainingTimestamp.ShouldBeNull();
    [Fact] void should_preserve_the_committed_migrations() => _pending.ShouldBeEmpty();
}
