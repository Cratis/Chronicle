// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run.given;

public abstract class a_read_model_with_a_failing_position_deletion<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    readonly PositionDeletionFailure _failure = new();

    protected Exception RebuildFailure { get; } = new InvalidOperationException("injected failure after deleting the applied position");

    protected abstract THarness CreateHarnessWithInterceptor(IInterceptor interceptor);

    protected sealed override THarness CreateSqlHarness() => CreateHarnessWithInterceptor(_failure);

    protected void FailAfterDeletingAppliedPosition() => _failure.Arm(RebuildFailure);

    sealed class PositionDeletionFailure : DbCommandInterceptor
    {
        Exception? _failure;

        public void Arm(Exception failure) => _failure = failure;

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            // The rebuild deletes the rows before the positions, so a deleted position means that both deletions have run.
            // Without the outer transaction they would be durable by now.
            if (result > 0 &&
                command.CommandText.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase) &&
                command.CommandText.Contains(WellKnownTableNames.SinkAppliedPositions, StringComparison.Ordinal) &&
                Interlocked.Exchange(ref _failure, null) is { } failure)
            {
                throw failure;
            }

            return ValueTask.FromResult(result);
        }
    }
}
