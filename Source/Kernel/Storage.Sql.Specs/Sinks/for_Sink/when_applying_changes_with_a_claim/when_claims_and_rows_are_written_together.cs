// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_in_one_transaction.given;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// Runs the durable claimed-write contract through the database sink.
/// </summary>
/// <typeparam name="THarness">The database supplying the sink.</typeparam>
[PerFactSpecificationLifecycle]
public abstract class when_claims_and_rows_are_written_together<THarness> : a_cycle_with_failure_injection<THarness>
    where THarness : ISqlSinkHarness
{
    /// <summary>
    /// Commit failure loses the claim, keyed row and joined updates; retry keeps them together.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_lose_or_keep_the_claim_and_changes_together()
    {
        await Apply("join", 1, Set(("joinId", "match"), ("x", 1)));
        await Deliver(_sink, "seed", Claim("seed", 2), Set(("x", 1)));
        var claim = Claim("event", 3);
        Change[] changes = [KeyedFromJoin("joinId", "match", ("x", 3)), Set(("x", 4))];

        // Use a failure the providers will not retry before we can inspect the rolled-back state.
        var refusal = new InvalidOperationException("Simulated refusal before commit");
        _capture.FailNextCommitBeforeSending(refusal);

        var failure = await Catch.Exception(async () => await Deliver(_sink, "row", claim, changes));

        ReferenceEquals(failure, refusal).ShouldBeTrue();
        (await Row("row")).ShouldBeNull();
        (await _sink.HasClaim("row", claim)).ShouldBeFalse();
        Convert.ToInt32((await Row("join"))!["x"], System.Globalization.CultureInfo.InvariantCulture).ShouldEqual(1);

        (await Deliver(_sink, "row", claim, changes)).Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        (await _sink.HasClaim("row", claim)).ShouldBeTrue();
        Convert.ToInt32((await Row("row"))!["x"], System.Globalization.CultureInfo.InvariantCulture).ShouldEqual(4);
        Convert.ToInt32((await Row("join"))!["x"], System.Globalization.CultureInfo.InvariantCulture).ShouldEqual(3);
    }

    /// <summary>
    /// A provider failure can quote the row it refused, so a claimed write reports it without that text.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_not_expose_the_row_key_when_the_provider_refuses_the_write()
    {
        const string rowKey = "sensitive-row-key";
        await Deliver(_sink, "seed", Claim("seed", 1), Set(("x", 1)));
        _capture.FailNextCommitBeforeSending(new PostgresException($"Refused {rowKey}", "ERROR", "ERROR", PostgresErrorCodes.CheckViolation));

        var failure = await Catch.Exception(async () => await Deliver(_sink, rowKey, Claim("event", 2), Set(("x", 2))));

        failure.ShouldBeOfExactType<SinkClaimTransactionFailed>();
        failure.ToString().Contains(rowKey, StringComparison.Ordinal).ShouldBeFalse();
    }

    /// <summary>
    /// Writers racing to add the optional column must both be able to store a claim.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_keep_both_first_claimed_writes_and_leave_existing_rows_unchanged()
    {
        await Apply("old", 1, Set(("group", "unchanged")));
        var other = AnotherSink();
        var first = Claim("a", 2);
        var second = Claim("b", 3);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _capture.BeforeCommand(command => command.Contains("ALTER TABLE", StringComparison.OrdinalIgnoreCase) && IsClaimCommand(command), async _ =>
        {
            entered.TrySetResult();
            await resume.Task.WaitAsync(TimeSpan.FromSeconds(20));
        });

        var firstWrite = Deliver(_sink, "a", first, Set(("x", 2)));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var checking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _capture.AfterCommand(command => command.Contains("pg_attribute", StringComparison.Ordinal) || command.Contains("sys.columns", StringComparison.Ordinal) || command.Contains("pragma_table_xinfo", StringComparison.Ordinal), _ =>
        {
            checking.TrySetResult();
            return Task.CompletedTask;
        });
        var secondWrite = Deliver(other, "b", second, Set(("x", 3)));
        try
        {
            await checking.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            resume.TrySetResult();
        }

        var results = await Task.WhenAll(firstWrite, secondWrite).WaitAsync(TimeSpan.FromSeconds(30));

        results.Select(result => result.Outcome).ShouldEqual([SinkClaimOutcome.Stored, SinkClaimOutcome.Stored]);
        (await _sink.HasClaim("a", first)).ShouldBeTrue();
        (await _sink.HasClaim("b", second)).ShouldBeTrue();
        (await Row("old"))!["group"].ShouldEqual("unchanged");
    }

    /// <summary>
    /// A pre-claims writer can insert or update ordinary columns without invalidating a claim.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_preserve_claims_through_legacy_and_ordinary_writes()
    {
        var claim = Claim("one", 1);
        await Deliver(_sink, "row", claim, Set(("group", "old")));

        await Execute($"INSERT INTO {Quote(TableName)} ({Quote("id")}, {Quote("group")}) VALUES ('legacy', 'inserted')");
        await Execute($"UPDATE {Quote(TableName)} SET {Quote("group")} = 'updated' WHERE {Quote("id")} = 'row'");
        await Apply("row", 2, Set(("x", 1)));

        (await Row("legacy"))!["group"].ShouldEqual("inserted");
        (await Row("row"))!["group"].ShouldEqual("updated");
        (await _sink.HasClaim("row", claim)).ShouldBeTrue();
    }

    /// <summary>
    /// A promoted replay accepts live claims, whether or not the replay used claims itself.
    /// </summary>
    /// <param name="claimed">Whether the replay itself uses claims.</param>
    /// <returns>Awaitable task.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_accept_live_claims_after_replay_without_needing_to_add_the_column(bool claimed)
    {
        var replay = new ReplayContext(new ReadModelType("cycle-read-model", ReadModelGeneration.First), TableName, $"{TableName}-revert", DateTimeOffset.UtcNow);
        var replayClaim = Claim("replayed", 1);
        await _sink.BeginReplay(replay);
        _capture.ThrowBeforeCommand(command => command.Contains("ALTER TABLE", StringComparison.OrdinalIgnoreCase) && IsClaimCommand(command), new InvalidOperationException("Replay did not create the claim column."));
        if (claimed)
        {
            (await Deliver(_sink, "row", replayClaim, Set(("group", "replayed")))).Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        }
        else
        {
            await Apply("row", 1, Set(("group", "replayed")));
        }

        await _sink.EndReplay(replay);
        var liveClaim = Claim("live", 2);
        (await Deliver(_sink, "row", liveClaim, Set(("x", 2)))).Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        (await _sink.HasClaim("row", replayClaim)).ShouldEqual(claimed);
        (await _sink.HasClaim("row", liveClaim)).ShouldBeTrue();
        (await Row("row"))!["group"].ShouldEqual("replayed");
    }

    /// <summary>
    /// Replacing the row discards the claim for its previous contents.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_clear_the_claim_when_the_row_is_replaced()
    {
        var claim = Claim("row", 1);
        await Deliver(_sink, "row", claim, Set(("group", "before")));
        var state = new System.Dynamic.ExpandoObject();
        ((IDictionary<string, object?>)state)["group"] = "after";

        (await _sink.ReplaceIsolated("row", state, 2)).ShouldEqual(IsolatedReplaceResult.Replaced);

        (await _sink.HasClaim("row", claim)).ShouldBeFalse();
        (await Row("row"))!["group"].ShouldEqual("after");
    }

    /// <summary>
    /// Creates a claim for an event from the given partition.
    /// </summary>
    /// <param name="partition">The event's partition.</param>
    /// <param name="sequence">The event's position.</param>
    /// <returns>The delivery's claim.</returns>
    protected static SinkWriteClaim Claim(string partition, ulong sequence) => new(new("cycle", "events"), partition, sequence, null, SinkClaimedWrite.Main);

    /// <summary>
    /// Applies the event with its claim.
    /// </summary>
    /// <param name="sink">The writer.</param>
    /// <param name="id">The keyed row.</param>
    /// <param name="claim">The delivery's claim.</param>
    /// <param name="changes">The direct and joined changes.</param>
    /// <returns>The committed write outcome.</returns>
    protected static Task<SinkClaimResult> Deliver(ISink sink, Key id, SinkWriteClaim claim, params Change[] changes) =>
        sink.ApplyChangesWithClaim(id, new FixedChangeset(changes), claim.SequenceNumber, SinkWriteMode.Always, claim, immediately: true);

    /// <summary>
    /// Identifies SQL operating on the optional claims column.
    /// </summary>
    /// <param name="command">The command text.</param>
    /// <returns>Whether the command references the column.</returns>
    protected static bool IsClaimCommand(string command) => command.Contains("__claims", StringComparison.Ordinal);
}
