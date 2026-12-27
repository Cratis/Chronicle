// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Runtime.ExceptionServices;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// Specifies transactions interleaving on separate writer connections.
/// </summary>
/// <typeparam name="THarness">The database supplying the writers.</typeparam>
public abstract class when_silos_deliver_claimed_writes_at_the_same_time<THarness> : when_claims_and_rows_are_written_together<THarness>
    where THarness : ISqlSinkHarness
{
    /// <summary>
    /// Two deliveries reach the same initially absent row; a second event must not be lost, and a second delivery of
    /// the same event must not apply its join. The first delivery stops just before loading its keyed row.
    /// </summary>
    /// <param name="sameEvent">Whether both deliveries represent the same event.</param>
    /// <returns>Awaitable task.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_apply_each_distinct_event_once_when_the_row_appears_between_the_claim_check_and_load(bool sameEvent)
    {
        await Apply("target", 1, Set(("joinId", "match")));
        await Deliver(_sink, "seed", Claim("seed", 2), Set(("x", 0)));
        var first = Claim("first", 4);
        var second = sameEvent ? first : Claim("second", 3);
        var other = AnotherSink();
        SinkClaimResult? competing = null;
        Change[] competingChanges = [KeyedFromJoin("joinId", "match", ("x", 10)), AddChild("winner")];
        _capture.BeforeCommand(command => IsClaimCommand(command) && command.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase), _ =>
        {
            // AFTER the claim lookup's reader is sent, pause at the next data statement, before any join or keyed load.
            // PostgreSQL leaves the table name unquoted, so match the bare name.
            _capture.BeforeCommand(command => command.Contains(TableName, StringComparison.Ordinal) && !IsClaimCommand(command), async _ =>
                competing = await Deliver(other, "row", second, competingChanges));
            return Task.CompletedTask;
        });
        _capture.Clear();
        var changes = sameEvent ? competingChanges : [KeyedFromJoin("joinId", "match", ("x", 20)), AddChild("second-child")];

        var result = await Deliver(_sink, "row", first, changes);

        if (sameEvent)
        {
            CommittedUpdatesWithoutClaimColumn().ShouldEqual(1);
        }

        competing!.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        result.Outcome.ShouldEqual(sameEvent ? SinkClaimOutcome.AlreadyClaimed : SinkClaimOutcome.Stored);
        (await _sink.HasClaim("row", first)).ShouldBeTrue();
        (await _sink.HasClaim("row", second)).ShouldBeTrue();
        ChildCount(await Row("row")).ShouldEqual(sameEvent ? 1 : 2);
        Convert.ToInt32((await Row("target"))!["x"], CultureInfo.InvariantCulture).ShouldEqual(sameEvent ? 10 : 20);
    }

    /// <summary>
    /// Events writing their own row and joining each other's row must survive the database choosing a deadlock victim.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_commit_each_event_once_after_a_cross_join_deadlock()
    {
        await Apply("a", 1, Set(("joinId", "a")));
        await Apply("b", 2, Set(("joinId", "b")));
        await Deliver(_sink, "seed", Claim("seed", 3), Set(("x", 0)));
        var other = AnotherSink();
        var a = Claim("a", 4);
        var b = Claim("b", 5);
        var bothLocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstLocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var locked = 0;
        void Arm() => _capture.AfterCommand(command => IsReadModelUpdate(command) && IsClaimCommand(command), async _ =>
        {
            if (Interlocked.Increment(ref locked) == 1)
            {
                Arm();
                firstLocked.TrySetResult();
                await WaitForTheOtherDelivery(bothLocked.Task);
            }
            else
            {
                bothLocked.TrySetResult();
            }
        });

        Arm();
        _capture.Clear();

        // EF reports no failed command when the victim learns of the deadlock while reading a result, so watch what the provider throws.
        // Other specifications run in this process; only failures raised while making these deliveries count.
        var delivering = new AsyncLocal<bool> { Value = true };
        var deadlocks = 0;
        static bool IsDeadlock(Exception exception) => exception switch
        {
            PostgresException postgres => string.Equals(postgres.SqlState, PostgresErrorCodes.DeadlockDetected, StringComparison.Ordinal),
            SqlException sql => sql.Number == 1205,
            _ => false
        };

        void Observe(object? sender, FirstChanceExceptionEventArgs thrown)
        {
            if (delivering.Value && IsDeadlock(thrown.Exception))
            {
                Interlocked.Increment(ref deadlocks);
            }
        }

        SinkClaimResult[] results;
        AppDomain.CurrentDomain.FirstChanceException += Observe;
        try
        {
            var left = Deliver(_sink, "a", a, KeyedFromJoin("joinId", "b", ("x", 4)), AddChild("left"));
            await firstLocked.Task.WaitAsync(TimeSpan.FromSeconds(20));
            var right = Deliver(other, "b", b, KeyedFromJoin("joinId", "a", ("x", 5)), AddChild("right"));
            results = await Task.WhenAll(left, right).WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Observe;
            delivering.Value = false;
        }

        deadlocks.ShouldBeGreaterThan(0);
        ClaimingTransactions().Except(CommittedTransactions()).ShouldNotBeEmpty();
        CommittedUpdatesWithoutClaimColumn().ShouldEqual(4);
        results.Select(result => result.Outcome).ShouldEqual([SinkClaimOutcome.Stored, SinkClaimOutcome.Stored]);
        ChildCount(await Row("a")).ShouldEqual(1);
        ChildCount(await Row("b")).ShouldEqual(1);
        Convert.ToInt32((await Row("a"))!["x"], CultureInfo.InvariantCulture).ShouldEqual(5);
        Convert.ToInt32((await Row("b"))!["x"], CultureInfo.InvariantCulture).ShouldEqual(4);
        (await Deliver(_sink, "a", a, Set(("x", 99)))).Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
        (await Deliver(other, "b", b, Set(("x", 99)))).Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    }

    /// <summary>
    /// A reader that prevents the first ALTER must not make the delivery wait for the reader to finish.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_fail_without_writing_when_a_reader_holds_the_table_lock()
    {
        await Apply("existing", 1, Set(("x", 1)));
        var claim = Claim("existing", 2);
        var connectionString = _harness.ConnectionString;
        await using DbConnection connection = connectionString.GetDatabaseType() == DatabaseType.PostgreSql
            ? new NpgsqlConnection(connectionString)
            : new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using (var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
#pragma warning disable CA2100 // Only a specification-owned table identifier is interpolated.
            command.CommandText = $"SELECT COUNT(*) FROM {Quote(TableName)}";
#pragma warning restore CA2100
            await command.ExecuteScalarAsync();

            var failure = await Catch.Exception(async () => await Deliver(_sink, "existing", claim, Set(("x", 2))).WaitAsync(TimeSpan.FromSeconds(10)));
            var lockTimedOut = failure is SqlException { Number: 1222 } ||
                (failure is PostgresException postgres && string.Equals(postgres.SqlState, PostgresErrorCodes.LockNotAvailable, StringComparison.Ordinal));
            lockTimedOut.ShouldBeTrue();
            await transaction.RollbackAsync();
        }

        Convert.ToInt32((await Row("existing"))!["x"], CultureInfo.InvariantCulture).ShouldEqual(1);
        (await _sink.HasClaim("existing", claim)).ShouldBeFalse();
        (await Deliver(_sink, "existing", claim, Set(("x", 2)))).Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        Convert.ToInt32((await Row("existing"))!["x"], CultureInfo.InvariantCulture).ShouldEqual(2);
        (await _sink.HasClaim("existing", claim)).ShouldBeTrue();
    }

    static async Task WaitForTheOtherDelivery(Task locked)
    {
        try
        {
            await locked.WaitAsync(TimeSpan.FromSeconds(20));
        }
        catch (TimeoutException)
        {
            // A timeout would be retried, and that retry could be mistaken for the other delivery.
            throw new InvalidOperationException("The other delivery never locked its row.");
        }
    }

    HashSet<Guid?> CommittedTransactions() =>
        _capture.Operations.Where(operation => operation.Phase == "commit.completed").Select(operation => operation.TransactionId).ToHashSet();

    HashSet<Guid?> ClaimingTransactions() =>
        _capture.Operations.Where(operation => operation.Phase == "command.executed" && operation.TransactionId is not null &&
            operation.Sql is { } sql && IsReadModelUpdate(sql) && IsClaimCommand(sql)).Select(operation => operation.TransactionId).ToHashSet();

    int CommittedUpdatesWithoutClaimColumn()
    {
        var committed = CommittedTransactions();
        return _capture.Operations.Count(operation => operation.Phase == "command.requested" && committed.Contains(operation.TransactionId) &&
            operation.Sql is { } sql && IsReadModelUpdate(sql) && !IsClaimCommand(sql));
    }
}
