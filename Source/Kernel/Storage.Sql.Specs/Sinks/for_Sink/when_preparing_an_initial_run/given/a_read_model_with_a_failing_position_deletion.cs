// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run.given;

public abstract class a_read_model_with_a_failing_position_deletion<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    readonly SqlCommandCapture _capture = new();

    protected Exception PositionDeletionFailure { get; } = new InvalidOperationException("injected position deletion failure");

    protected abstract THarness CreateHarness(SqlCommandCapture capture);

    protected sealed override THarness CreateSqlHarness() => CreateHarness(_capture);

    protected void FailPositionDeletion() => _capture.ThrowBeforeCommand(
        sql => sql.Contains("DELETE", StringComparison.OrdinalIgnoreCase) && sql.Contains(WellKnownTableNames.SinkAppliedPositions, StringComparison.Ordinal),
        PositionDeletionFailure);
}
