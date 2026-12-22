// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_it_is_cancelled_right_after_taking_the_lock : an_interrupted_migration
{
    protected override DbCommandInterceptor InterruptMigration(CancellationTokenSource cancellation) => new CancelAfterLockInsert(cancellation);

    [Fact] public void should_propagate_cancellation() => (_migrationFailure is OperationCanceledException).ShouldBeTrue();

    sealed class CancelAfterLockInsert(CancellationTokenSource cancellation) : DbCommandInterceptor
    {
        public override async ValueTask<object?> ScalarExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            object? result,
            CancellationToken cancellationToken = default)
        {
            if (IsLockInsert(command) && result is 1L)
            {
                await cancellation.CancelAsync();
            }

            return result;
        }
    }
}
