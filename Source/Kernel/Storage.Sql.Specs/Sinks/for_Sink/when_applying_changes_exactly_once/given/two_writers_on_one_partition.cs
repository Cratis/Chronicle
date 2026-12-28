// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once.given;

public abstract class two_writers_on_one_partition<THarness> : for_Sink.given.an_accumulating_sql_read_model<THarness>
    where THarness : ISqlSinkHarness, new()
{
    static readonly TimeSpan _lockWait = TimeSpan.FromSeconds(10);
    readonly SqlCommandCapture _capture = new();
    ISink _otherSink;

    protected abstract THarness CreateHarness(SqlCommandCapture capture);

    protected sealed override THarness CreateSqlHarness() => CreateHarness(_capture);

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 10UL, SinkWriteMode.ExactlyOnce);
        _otherSink = _sqlHarness.CreateSink(CreateReadModelDefinition());
        (await _otherSink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document)).ShouldBeTrue();
    }

    protected async Task<(SinkWriteResult First, SinkWriteResult Second)> Overlap(
        (EventSequenceNumber Sequence, int Count) firstWrite,
        (EventSequenceNumber Sequence, int Count) secondWrite,
        bool freshPartition = false)
    {
        if (freshPartition)
        {
            _key = FreshPartition();
        }

        Task<SinkWriteResult>? second = null;
        _capture.AfterCommand(
            sql => freshPartition ? SqlCommandCapture.CountStatements(sql, "INSERT INTO", WellKnownTableNames.SinkAppliedPositions) > 0 : IsPositionStatement(sql),
            async command =>
            {
                second = Write(_otherSink, secondWrite.Sequence, secondWrite.Count);
                var waitQuery = command.Connection switch
                {
                    NpgsqlConnection connection => WaitOnPostgreSql(connection.ProcessID),
                    SqlConnection connection => WaitOnSqlServer(connection.ServerProcessId),
                    _ => throw new InvalidOperationException("The writers must use PostgreSQL or SQL Server")
                };
                await WaitForSecondWriter(second, waitQuery);
            });
        var first = await Write(_sink, firstWrite.Sequence, firstWrite.Count);
        return (first, await second!.WaitAsync(_lockWait));
    }

    protected async Task<(SinkWriteResult Newer, SinkWriteResult Older)> InsertBelowAnInFlightClaim()
    {
        _key = FreshPartition();
        SinkWriteResult? older = null;

        // On a fresh partition this is after the newer writer's conditional update found no row,
        // or after its position read on implementations that do not yet claim first.
        _capture.AfterCommand(IsPositionStatement, async _ => older = await Write(_otherSink, 11UL, 11).WaitAsync(_lockWait));
        var newer = await Write(_sink, 12UL, 12);
        return (newer, older!);
    }

    protected async Task<ulong> StoredPosition()
    {
        var readModelKey = SinkAppliedPosition.Digest(CreateReadModelDefinition().Identifier.Value);
        var partitionKey = SinkAppliedPosition.PartitionKeyIn(
            SinkAppliedPosition.DestinationPrefix("test-event-store", "test-namespace", ContainerName),
            $"{_key}");
        await using var context = OpenInspectionContext();
        var stored = await context.SinkAppliedPositions
            .Where(position => position.ReadModelKey == readModelKey && position.PartitionKey == partitionKey)
            .Select(position => position.EventSequenceNumber)
            .SingleAsync();
        return SinkCycleReceipt.FromStored(stored);
    }

    static Key FreshPartition() => new("counter-2", ArrayIndexers.NoIndexers);

    static bool IsPositionStatement(string sql) => sql.Contains(WellKnownTableNames.SinkAppliedPositions, StringComparison.Ordinal);

    static FormattableString WaitOnPostgreSql(int blocker) =>
        $"""
        SELECT 1 AS "Value" FROM pg_stat_activity
        WHERE datname = current_database() AND wait_event_type = 'Lock' AND {blocker} = ANY(pg_blocking_pids(pid))
        """;

    static FormattableString WaitOnSqlServer(int blocker) =>
        $"""
        SELECT 1 AS [Value] FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND blocking_session_id = {blocker}
        """;

    Task<SinkWriteResult> Write(ISink sink, EventSequenceNumber sequence, int count) =>
        sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(count), sequence, SinkWriteMode.ExactlyOnce);

    async Task WaitForSecondWriter(Task<SinkWriteResult> second, FormattableString query)
    {
        await using var context = OpenInspectionContext();
        using var deadline = new CancellationTokenSource(_lockWait);
        using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        try
        {
            // The paused writer can continue once its competitor commits or the database confirms it is blocked.
            // The deadline only bounds this diagnostic; no assertion depends on the amount of time elapsed.
            while (!second.IsCompleted && !await context.Database.SqlQuery<int>(query).AnyAsync(deadline.Token))
            {
                await poll.WaitForNextTickAsync(deadline.Token);
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
        }
    }
}
