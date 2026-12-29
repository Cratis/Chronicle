// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public abstract class a_migration_blocked_by_another_process : a_cluster_database
{
    protected string? _abandonedTimestamp;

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

    protected sealed class OnRejectedLockInsert(int attempt, Func<CancellationToken, Task> onRejected) : DbCommandInterceptor
    {
        int _rejected;

        public override async ValueTask<object?> ScalarExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            object? result,
            CancellationToken cancellationToken = default)
        {
            if (IsLockInsert(command) && result is 0L && ++_rejected == attempt)
            {
                await onRejected(cancellationToken);
            }

            return result;
        }
    }
}
