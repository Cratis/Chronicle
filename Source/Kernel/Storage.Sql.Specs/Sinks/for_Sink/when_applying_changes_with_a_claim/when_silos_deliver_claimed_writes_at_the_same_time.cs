// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Data.Common;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.EntityFrameworkCore;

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
            _capture.BeforeCommand(command => command.Contains(Quote(TableName), StringComparison.Ordinal) && !IsClaimCommand(command), async _ =>
            {
                competing = await Deliver(other, "row", second, competingChanges);
            });
            return Task.CompletedTask;
        });
        _capture.Clear();
        Change[] changes = sameEvent ? competingChanges : [KeyedFromJoin("joinId", "match", ("x", 20)), AddChild("second-child")];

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
        Action? arm = null;
        arm = () => _capture.AfterCommand(command => IsReadModelUpdate(command) && IsClaimCommand(command), async _ =>
        {
            if (Interlocked.Increment(ref locked) == 1)
            {
                arm!();
                firstLocked.TrySetResult();
                await bothLocked.Task.WaitAsync(TimeSpan.FromSeconds(20));
            }
            else
            {
                bothLocked.TrySetResult();
            }
        });
        arm();
        _capture.Clear();

        var left = Deliver(_sink, "a", a, KeyedFromJoin("joinId", "b", ("x", 4)), AddChild("left"));
        await firstLocked.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var right = Deliver(other, "b", b, KeyedFromJoin("joinId", "a", ("x", 5)), AddChild("right"));
        var results = await Task.WhenAll(left, right);

        _capture.Operations.Any(operation => operation.Phase == "command.failed").ShouldBeTrue();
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
    [Fact]
    public async Task should_fail_without_writing_when_a_reader_holds_the_table_lock()
    {
        await Apply("existing", 1, Set(("x", 1)));
        var claim = Claim("row", 2);
        await using var context = OpenInspectionContext();
        await using (var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
#pragma warning disable EF1002 // Only a specification-owned table identifier is interpolated.
            await context.Database.SqlQueryRaw<int>($"SELECT 1 AS {Quote("Value")} FROM {Quote(TableName)}").ToListAsync();
#pragma warning restore EF1002
            var failure = await Catch.Exception(async () => await Deliver(_sink, "row", claim, Set(("x", 2))).WaitAsync(TimeSpan.FromSeconds(10)));
            (failure is DbException).ShouldBeTrue();
            await transaction.RollbackAsync();
        }

        (await Row("row")).ShouldBeNull();
        (await _sink.HasClaim("row", claim)).ShouldBeFalse();
        (await Deliver(_sink, "row", claim, Set(("x", 2)))).Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        (await _sink.HasClaim("row", claim)).ShouldBeTrue();
    }

    int CommittedUpdatesWithoutClaimColumn()
    {
        var committed = _capture.Operations.Where(operation => operation.Phase == "commit.completed").Select(operation => operation.TransactionId).ToHashSet();
        return _capture.Operations.Count(operation => operation.Phase == "command.requested" && committed.Contains(operation.TransactionId) &&
            operation.Sql is { } sql && IsReadModelUpdate(sql) && !IsClaimCommand(sql));
    }
}
