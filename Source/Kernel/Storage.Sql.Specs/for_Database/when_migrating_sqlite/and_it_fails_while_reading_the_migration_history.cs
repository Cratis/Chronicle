// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class and_it_fails_while_reading_the_migration_history : an_interrupted_migration
{
    readonly Exception _historyReadFailure = new InvalidOperationException();

    protected override DbCommandInterceptor InterruptMigration(CancellationTokenSource cancellation) => new FailHistoryRead(_historyReadFailure);

    [Fact] public void should_propagate_the_migration_failure() => _migrationFailure.ShouldEqual(_historyReadFailure);

    sealed class FailHistoryRead(Exception failure) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.Transaction is not null && command.CommandText.Contains("FROM \"__EFMigrationsHistory\"", StringComparison.Ordinal))
            {
                throw failure;
            }

            return new(result);
        }
    }
}
