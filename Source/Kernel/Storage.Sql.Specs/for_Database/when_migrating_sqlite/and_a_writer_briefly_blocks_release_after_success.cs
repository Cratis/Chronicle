// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_a_writer_briefly_blocks_release_after_success : a_writer_during_lock_release
{
    Exception? _failure;
    string? _remainingTimestamp;

    async Task Because()
    {
        _failure = await MigrateWithReleaseBlocked(exhaustReleaseBudget: false);
        using var deadline = new CancellationTokenSource(_migrationDeadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    [Fact] void should_have_contended_with_the_writer() => _releaseWasBlocked.ShouldBeTrue();
    [Fact] void should_finish_startup() => _failure.ShouldBeNull();
    [Fact] void should_release_its_lock() => _remainingTimestamp.ShouldBeNull();
}
