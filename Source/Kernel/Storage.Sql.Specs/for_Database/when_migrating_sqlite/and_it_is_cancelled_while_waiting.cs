// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_it_is_cancelled_while_waiting : a_migration_blocked_by_another_process
{
    string? _remainingTimestamp;
    Exception? _failure;

    async Task Because()
    {
        BoundedSqliteHistoryRepository.WaitLimitOverride.Value = TimeSpan.FromSeconds(5);
        using var cancellation = new CancellationTokenSource();
        var cancelOnContention = new OnRejectedLockInsert(1, _ => cancellation.CancelAsync());
        _failure = await ObserveMigration(MigrateCluster(_database, cancellation.Token, cancelOnContention), cancellation);
        using var deadline = new CancellationTokenSource(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    [Fact] void should_propagate_caller_cancellation() => (_failure is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_leave_the_other_processs_lock_untouched() => _remainingTimestamp.ShouldEqual(_abandonedTimestamp);
}
