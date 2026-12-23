// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run.given;

public abstract class a_read_model_with_a_failing_position_deletion<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    readonly RebuildSaveFailure _failure = new();

    protected Exception RebuildFailure { get; } = new InvalidOperationException("injected failure after saving the rebuild deletions");

    protected abstract THarness CreateHarnessWithInterceptor(IInterceptor interceptor);

    protected sealed override THarness CreateSqlHarness() => CreateHarnessWithInterceptor(_failure);

    protected void FailAfterRebuildSave() => _failure.Arm(RebuildFailure);

    sealed class RebuildSaveFailure : SaveChangesInterceptor
    {
        Exception? _failure;

        public void Arm(Exception failure) => _failure = failure;

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            // The position deletes have already run and EF has now saved the row deletion.
            // This hook still fires without the outer transaction, but those writes would then be durable.
            if (result > 0 && Interlocked.Exchange(ref _failure, null) is { } failure)
            {
                throw failure;
            }

            return ValueTask.FromResult(result);
        }
    }
}
